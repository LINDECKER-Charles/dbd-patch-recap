#!/usr/bin/env bash
# Cote HOTE de la livraison. Lance par livrer.sh depuis un fichier, entree standard fermee :
#   bash <dossier>/scripts/delivery/distant.sh <staging|prod> <DEPLOY_PATH> <dossier> <utilisateur-registre>
#
# Ordre : verrou -> reseaux partages ASSERTES -> pull -> base -> mot de passe du proprietaire ->
# migrate -> roles -> fichiers installes -> activation --wait -> digests verifies -> base prete ->
# sonde publique.
# Jusqu'a l'installation, tout tourne DEPUIS LE PAQUET (-f et --env-file du dossier de livraison) :
# un echec y laisse l'ancienne version servir ET le .env de DEPLOY_PATH la decrire, si bien
# qu'une commande manuelle sur l'hote ne demarre jamais la version refusee. Son schema doit rester
# compatible : migrations additives d'abord, retraits a la livraison suivante. Un echec de
# l'activation laisse en revanche le .env de la version tentee (EXPLOITATION.md, retour arriere).
set -euo pipefail
exec </dev/null   # `docker compose` lit stdin : rien a lui donner, ni a lui laisser avaler

target=$1 deploy_path=$2 work=$3 registry_user=$4
die() { echo "livraison distante: $*" >&2; exit 1; }
[[ "$target" =~ ^(staging|prod)$ ]] || die "cible inconnue"

mkdir -p "$deploy_path"
exec 9>"$deploy_path/.livraison.lock"
flock -w 900 9 || die "une autre livraison tient le verrou de $deploy_path"

# Les reseaux partages appartiennent a infra-vps : on ne les cree JAMAIS, on refuse sans eux.
docker network inspect edge >/dev/null 2>&1 || die "reseau 'edge' absent : deployer infra-vps d'abord"
declared() { sed -n "s/^$1=//p" "$work/.env" | tail -n 1; }
if [[ "$(declared COMPOSE_FILE)" == *compose.sauvegarde.yaml* ]]; then
  docker network inspect sauvegardes >/dev/null 2>&1 \
    || die "reseau 'sauvegardes' absent : cree par infra-vps (pile sauvegardes)"
fi
if [[ "$(declared COMPOSE_FILE)" == *compose.metriques.yaml* ]]; then
  docker network inspect observability >/dev/null 2>&1 || die "reseau 'observability' absent"
fi

# Un COMPOSE_PROJECT_NAME renomme creerait un volume NEUF ET VIDE : la base serait perdue.
project=$(declared COMPOSE_PROJECT_NAME)
if [[ -f "$deploy_path/.env" ]]; then
  previous=$(sed -n 's/^COMPOSE_PROJECT_NAME=//p' "$deploy_path/.env" | tail -n 1)
  [[ "$previous" == "$project" ]] || die "renommage du projet Compose refuse ($previous -> $project)"
fi

# Identifiants du registre : dossier ephemere, retire en sortie ; le jeton (lecture seule) est
# revoque par le job des que la livraison se termine.
DOCKER_CONFIG=$(mktemp -d)
export DOCKER_CONFIG
trap 'rm -rf "$DOCKER_CONFIG"' EXIT
docker login ghcr.io -u "$registry_user" --password-stdin < "$work/registry-token" >/dev/null
rm -f "$work/registry-token"

cd "$deploy_path"
# Avant l'installation, les calques et le dotenv du paquet, nommes explicitement : un
# COMPOSE_FILE relatif designerait les fichiers en service. Apres, ceux de DEPLOY_PATH.
delivered=(--project-directory "$deploy_path" --env-file "$work/.env")
IFS=: read -r -a layers <<< "$(declared COMPOSE_FILE)"
for layer in "${layers[@]}"; do delivered+=(-f "$work/$layer"); done
staged() { docker compose "${delivered[@]}" "$@"; }
compose() { docker compose --project-directory "$deploy_path" --env-file "$deploy_path/.env" "$@"; }

for attempt in 1 2 3 4 5; do
  staged --profile migrations pull --quiet && break
  [[ $attempt == 5 ]] && die "pull impossible"
  sleep $((attempt * 10))
done

# Socket local du conteneur (trust) : poser un role ne demande aucun mot de passe.
psql_owner='psql -X -q -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB"'
apply_role() {
  python3 "$work/scripts/delivery/roles.py" "$work/.env" "$1" | staged exec -T postgres sh -c "$psql_owner"
}

staged up -d --no-build --wait --wait-timeout 180 postgres
# POSTGRES_PASSWORD n'est lu qu'a l'initdb : le reposer rend sa rotation effective avant migrate.
apply_role owner
staged run --rm --no-deps migrate
apply_role api
apply_role worker
if [[ "$(declared COMPOSE_FILE)" == *compose.sauvegarde.yaml* ]]; then
  apply_role sauvegarde
fi

# Installation atomique (rename) des fichiers du commit livre ; le dotenv reste en 0600.
install -m 0644 "$work"/compose*.yaml "$deploy_path/"
install -m 0600 "$work/.env" "$deploy_path/.env.livraison"
mv -f "$deploy_path/.env.livraison" "$deploy_path/.env"

compose up -d --no-build --wait --wait-timeout 180 --remove-orphans

for service in api worker web; do
  key=$(echo "$service" | tr '[:lower:]' '[:upper:]')_IMAGE
  container=$(compose ps -q "$service")
  [[ -n "$container" ]] || die "conteneur absent : $service"
  actual=$(docker inspect --format '{{.Config.Image}}' "$container")
  [[ "$actual" == "$(declared "$key")" ]] || die "$service ne tourne pas sur le digest livre"
done

# /health/live suffit au conteneur ; la livraison exige aussi la base jointe.
compose exec -T api curl --fail --silent --show-error --output /dev/null http://127.0.0.1:8080/health/ready

# Sonde publique par l'edge : le premier certificat peut demander quelques dizaines de secondes.
domain=$(declared CADDY_DOMAINS | tr ',' ' ' | awk '{print $1}')
for attempt in $(seq 1 18); do
  if curl --fail --silent --show-error --max-time 10 --output /dev/null "https://$domain/healthz" \
     && curl --fail --silent --show-error --max-time 10 --output /dev/null "https://$domain/config.json" \
     && curl --fail --silent --show-error --max-time 15 --output /dev/null "https://$domain/api/patches"; then
    echo "livraison $target : https://$domain sert $(declared APPLICATION_VERSION)"
    exit 0
  fi
  sleep 5
done
die "https://$domain ne repond pas apres 90 s (DNS, certificat ou edge)"
