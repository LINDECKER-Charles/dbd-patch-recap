#!/usr/bin/env bash
# Livraison d'UNE cible (staging ou prod), lancee par .github/workflows/_deploy.yml sur le runner.
#
# Ce qui part sur l'hote : les fichiers Compose du commit livre, le dotenv de la cible complete
# par la livraison (calques, digests), l'outillage distant, et le jeton du job dans un fichier.
# Tout ce qui peut etre refuse l'est ICI, avant le premier SSH : un calque incomplet, un port
# publie, un digest qui ne serait pas celui du build.
#
# Entrees (environnement) : TARGET, SSH_HOST, SSH_USER (defaut root), DEPLOY_PATH, ENV_FILE,
# API_IMAGE, WORKER_IMAGE, WEB_IMAGE (references par digest), REGISTRY_USER, REGISTRY_TOKEN,
# APPLICATION_VERSION (SHA livre).
set -euo pipefail

die() { echo "livraison: $*" >&2; exit 1; }

[[ "${TARGET:-}" =~ ^(staging|prod)$ ]] || die "TARGET doit valoir staging ou prod"
[[ "${SSH_HOST:-}" =~ ^[A-Za-z0-9._-]+$ ]] || die "SSH_HOST invalide"
ssh_user="${SSH_USER:-root}"
[[ "$ssh_user" =~ ^[A-Za-z0-9_-]+$ ]] || die "SSH_USER invalide"
[[ "${DEPLOY_PATH:-}" =~ ^/[A-Za-z0-9._/-]+$ ]] || die "DEPLOY_PATH doit etre un chemin absolu simple"
for image in "${API_IMAGE:-}" "${WORKER_IMAGE:-}" "${WEB_IMAGE:-}"; do
  [[ "$image" =~ ^ghcr\.io/[a-z0-9._/-]+@sha256:[0-9a-f]{64}$ ]] || die "image attendue par digest : $image"
done
[[ "${APPLICATION_VERSION:-}" =~ ^[0-9a-f]{40}$ ]] || die "APPLICATION_VERSION doit etre un SHA complet"
[[ -n "${REGISTRY_TOKEN:-}" ]] || die "REGISTRY_TOKEN absent"
[[ "${REGISTRY_USER:-}" =~ ^[A-Za-z0-9-]+$ ]] || die "REGISTRY_USER invalide"

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
umask 077

# Le dotenv d'un poste Windows arrive en CRLF : un \r invisible finirait chaque valeur sur l'hote.
printf '%s\n' "${ENV_FILE:?ENV_FILE absent}" | tr -d '\r' > "$work/env.source"

value() { # derniere affectation, comme Compose ; jamais imprimee
  sed -n "s/^$1=//p" "$work/env.source" | tail -n 1 | sed -e 's/^["'\'']//' -e 's/["'\'']$//'
}
# Le mot de passe de la base locale est publie (.env.example) : il n'est jamais livre.
local_password=$(sed -n 's/^POSTGRES_PASSWORD=//p' .env.example | tr -d '')
[[ -n "$local_password" ]] || die ".env.example : POSTGRES_PASSWORD introuvable"
check_password() { # $1 : cle du dotenv ; la valeur n'est jamais imprimee
  local secret
  secret=$(value "$1")
  [[ "$secret" =~ ^[A-Za-z0-9_-]{16,}$ ]] || die "$1 : 16 caracteres au moins, lettres, chiffres, - et _"
  [[ "$secret" != "$local_password" ]] || die "$1 : mot de passe de la base locale, publie dans le depot"
}

project=$(value COMPOSE_PROJECT_NAME)
[[ "$project" == "dbd-recap-$TARGET" ]] || die "COMPOSE_PROJECT_NAME doit valoir dbd-recap-$TARGET"
[[ "$(value POSTGRES_USER)" =~ ^([a-z_][a-z0-9_]*)?$ ]] || die "POSTGRES_USER : identifiant [a-z_][a-z0-9_]*"
# Un role par usage, un secret par role : verifier_compose.py controle les valeurs, il les veut
# distinctes.
for key in POSTGRES_PASSWORD API_DB_PASSWORD WORKER_DB_PASSWORD; do
  check_password "$key"
done
[[ "$(value API_DB_PASSWORD)" != "$(value POSTGRES_PASSWORD)" ]] || die "API_DB_PASSWORD doit differer du proprietaire"
for other in POSTGRES_PASSWORD API_DB_PASSWORD; do
  [[ "$(value WORKER_DB_PASSWORD)" != "$(value "$other")" ]] || die "WORKER_DB_PASSWORD doit differer de $other"
done

# Calques : mesure d'audience, sauvegardes et origine Cloudflare n'existent qu'en production, et
# seulement declares. Jamais une variable vide dans un label `caddy.import` : un calque ou rien.
layers="compose.yaml:compose.deploy.yaml"
if [[ "$TARGET" == prod ]]; then
  umami=$(value UMAMI_WEBSITE_ID)
  if [[ -n "$umami" ]]; then
    [[ "$umami" =~ ^[0-9a-f]{8}-[0-9a-f]{4}-[1-8][0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$ ]] \
      || die "UMAMI_WEBSITE_ID doit etre un UUID en minuscules"
    layers+=":compose.umami.yaml"
  fi
  backup=$(value BACKUP_ROLE_PASSWORD)
  if [[ -n "$backup" ]]; then
    check_password BACKUP_ROLE_PASSWORD
    layers+=":compose.sauvegarde.yaml"
  fi
  case "$(value CLOUDFLARE_ORIGIN_ONLY | tr '[:upper:]' '[:lower:]')" in
    true) layers+=":compose.cloudflare.yaml" ;;
    ""|false) ;;
    *) die "CLOUDFLARE_ORIGIN_ONLY : true, false ou vide" ;;
  esac
fi
# L'API ne sert pas encore /metrics : le calque ferait sonner CibleInjoignable (critique) chez
# infra-vps. Retirer ce refus dans le meme changement que MapMetrics, en y rajoutant
# `layers+=":compose.metriques.yaml"` (calque deja valide par la CI).
case "$(value METRICS_ENABLED | tr '[:upper:]' '[:lower:]')" in
  ""|false) ;;
  true) die "METRICS_ENABLED=true refuse : l'API ne sert pas /metrics" ;;
  *) die "METRICS_ENABLED : true, false ou vide" ;;
esac

# Les cles que la livraison possede sont retirees du dotenv puis reposees : un hote garde ainsi
# un .env qui decrit exactement ce qui tourne (`docker compose ps` dans DEPLOY_PATH suffit).
# Reseau prive : un /24 par pile et par cible dans 10.0.0.0/8, convention de l'hote mutualise
# (lodb 10.231, gup-feedback 10.232) dont les plages par defaut de Docker sont epuisees.
case "$TARGET" in
  staging) stack_subnet=10.233.1.0/24 ;;
  prod) stack_subnet=10.233.2.0/24 ;;
esac
grep -Ev '^(COMPOSE_FILE|COMPOSE_PATH_SEPARATOR|API_IMAGE|WORKER_IMAGE|WEB_IMAGE|APPLICATION_VERSION|OBSERVABILITY_ENVIRONMENT|STACK_SUBNET)=' \
  "$work/env.source" > "$work/.env" || true
{
  echo "# --- pose par la livraison ($APPLICATION_VERSION) ---"
  echo "COMPOSE_FILE=$layers"
  echo "COMPOSE_PATH_SEPARATOR=:"
  echo "API_IMAGE=$API_IMAGE"
  echo "WORKER_IMAGE=$WORKER_IMAGE"
  echo "WEB_IMAGE=$WEB_IMAGE"
  echo "APPLICATION_VERSION=$APPLICATION_VERSION"
  echo "OBSERVABILITY_ENVIRONMENT=$([[ "$TARGET" == prod ]] && echo production || echo test)"
  echo "STACK_SUBNET=$stack_subnet"
} >> "$work/.env"

# Resolution sur le runner : un calque qui reclame une variable absente echoue ici.
files=()
IFS=: read -r -a files <<< "$layers"
compose_args=(--project-directory . --env-file "$work/.env")
for file in "${files[@]}"; do compose_args+=(-f "$file"); done
docker compose "${compose_args[@]}" --profile migrations config --format json > "$work/resolved.json"
python3 scripts/delivery/verifier_compose.py "$work/resolved.json" "$project" \
  "$API_IMAGE" "$WORKER_IMAGE" "$WEB_IMAGE"

# Paquet : Compose du commit + outillage distant + dotenv. Le jeton voyage dans un fichier a part,
# jamais en argument (visible dans /proc) ni dans le dotenv archive.
mkdir -p "$work/paquet/scripts/delivery"
cp "${files[@]}" "$work/paquet/"
cp scripts/delivery/distant.sh scripts/delivery/roles.py "$work/paquet/scripts/delivery/"
cp "$work/.env" "$work/paquet/.env"
tar -C "$work/paquet" -czf "$work/paquet.tar.gz" .

ssh_opts=(-o BatchMode=yes -o StrictHostKeyChecking=yes)
target="$ssh_user@$SSH_HOST"
remote=$(ssh "${ssh_opts[@]}" "$target" 'mktemp -d /tmp/dbd-recap-livraison.XXXXXXXXXX' </dev/null)
[[ "$remote" =~ ^/tmp/dbd-recap-livraison\.[A-Za-z0-9]+$ ]] || die "dossier distant inattendu"
cleanup_remote() { ssh "${ssh_opts[@]}" "$target" "rm -rf -- '$remote'" </dev/null || true; }
trap 'cleanup_remote; rm -rf "$work"' EXIT

# `cat` lit ici des DONNEES sur l'entree standard, pas un script : c'est voulu.
ssh "${ssh_opts[@]}" "$target" "umask 077 && tar -xzf - -C '$remote'" < "$work/paquet.tar.gz"
printf '%s' "$REGISTRY_TOKEN" | ssh "${ssh_opts[@]}" "$target" "umask 077 && cat > '$remote/registry-token'"

# Le script distant s'execute DEPUIS UN FICHIER, entree standard fermee : `docker compose` lit
# stdin, et un `bash -s <<EOF` lui ferait avaler la suite du script sans rien signaler.
ssh "${ssh_opts[@]}" "$target" \
  "bash '$remote/scripts/delivery/distant.sh' '$TARGET' '$DEPLOY_PATH' '$remote' '$REGISTRY_USER'" </dev/null
