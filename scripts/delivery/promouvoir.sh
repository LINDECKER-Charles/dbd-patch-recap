#!/usr/bin/env bash
# Choix de la release a livrer en production, lance par .github/workflows/_promote.yml (checkout
# de main, historique complet, connecte au registre en lecture). Ne retague rien : :prod n'est
# pose qu'apres une livraison prod verte (ci.yml, mark-prod).
#
# Entrees (environnement) : GITHUB_REPOSITORY_OWNER, GITHUB_OUTPUT, FORCE (true : livrer meme si
# :prod designe deja ces digests). Sorties : ref, api, worker, web (references par digest), deploy.
# Refus ferme si le contenu applicatif de main differe du commit valide en staging.
set -euo pipefail
FORCE=${FORCE:-false}
img="ghcr.io/${GITHUB_REPOSITORY_OWNER,,}/dbd-recap"
digest_of() { # <service> <marque>
  docker buildx imagetools inspect "$img/$1:$2" --format '{{json .Manifest}}' \
    | python3 -c 'import json,sys; print(json.load(sys.stdin)["digest"])'
}
# Une image poussee avec attestation de provenance est un index : .Image rend alors une
# config par plateforme, d'ou le repli sur linux/amd64.
revision_of() { # <service> <marque>
  docker buildx imagetools inspect "$img/$1:$2" --format '{{json .Image}}' \
    | python3 -c 'import json,sys; d=json.load(sys.stdin); d=d if "config" in d else d["linux/amd64"]; print(d["config"]["Labels"]["org.opencontainers.image.revision"])'
}
release_of() { # <marque> -> commit commun aux trois images, vide si la marque manque
  local revision="" rev service
  for service in api worker web; do
    rev=$(revision_of "$service" "$1" 2>/dev/null) || { echo ""; return 0; }
    [ -z "$revision" ] || [ "$revision" = "$rev" ] || { echo "::error:::$1 melange deux commits" >&2; return 1; }
    revision=$rev
  done
  echo "$revision"
}
matches_main() { # <revision> : main porte exactement ce contenu applicatif
  [ -n "$1" ] && git cat-file -e "$1^{commit}" 2>/dev/null \
    && git diff --quiet "$1" HEAD -- back front tools/catalog docker media scripts/delivery 'compose*.yaml'
}

# :staging d'abord. Une livraison forcee alors que dev a deja avance (staging en avance
# sur main) relivre la version en service, :prod, validee en staging elle aussi.
source=staging
revision=$(release_of staging)
[ -n "$revision" ] || { echo "::error:::staging absent : livrer d'abord par dev -> test"; exit 1; }
if ! matches_main "$revision"; then
  prod_revision=""
  if [ "$FORCE" = true ]; then prod_revision=$(release_of prod); fi
  if matches_main "$prod_revision"; then
    source=prod
    revision=$prod_revision
  else
    echo "::error::main differe de la release validee en staging ($revision) : livrer d'abord par dev -> test"
    exit 1
  fi
fi

changed=false
for service in api worker web; do
  digest=$(digest_of "$service" "$source")
  echo "$service=$img/$service@$digest" >> "$GITHUB_OUTPUT"
  current=$(digest_of "$service" prod 2>/dev/null || true)
  [ "$current" = "$digest" ] || changed=true
done
echo "ref=$revision" >> "$GITHUB_OUTPUT"
if [ "$changed" = true ] || [ "$FORCE" = true ]; then echo "deploy=true"; else echo "deploy=false"; fi >> "$GITHUB_OUTPUT"
