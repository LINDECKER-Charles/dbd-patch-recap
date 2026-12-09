#!/bin/sh
# Ecrit /tmp/runtime/config.json A CHAQUE DEMARRAGE depuis les variables PUBLIC_*, puis passe la
# main a nginx. C'est ce qui permet a la meme image de servir staging et prod. Le systeme de
# fichiers est en lecture seule : le fichier vit sur le tmpfs /tmp, servi sous /config.json.
set -eu

reject_unsafe() {
    case "$2" in
        *'"'*|*'\'*|*' '*|*[[:cntrl:]]*)
            echo "entrypoint: $1 contient un caractere interdit (guillemet, antislash, espace, controle)." >&2
            exit 1 ;;
    esac
}

if [ -z "${PUBLIC_SITE_URL:-}" ]; then
    echo "entrypoint: PUBLIC_SITE_URL est vide ou absent." >&2
    exit 1
fi
case "$PUBLIC_SITE_URL" in
    http://*|https://*) ;;
    *) echo "entrypoint: PUBLIC_SITE_URL doit commencer par http:// ou https://." >&2; exit 1 ;;
esac
reject_unsafe PUBLIC_SITE_URL "$PUBLIC_SITE_URL"
site_url=$(printf '%s' "$PUBLIC_SITE_URL" | sed -e 's#/*$##')

environment="${PUBLIC_SITE_ENVIRONMENT:-development}"
case "$environment" in
    development|staging|production) ;;
    *) echo "entrypoint: PUBLIC_SITE_ENVIRONMENT inconnu ($environment)." >&2; exit 1 ;;
esac

# UUID en minuscules ou rien : le reconciler Umami refuse toute autre forme.
umami="${PUBLIC_UMAMI_WEBSITE_ID:-}"
if [ -n "$umami" ] && ! printf '%s' "$umami" | grep -Eq '^[0-9a-f]{8}-[0-9a-f]{4}-[1-8][0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$'; then
    echo "entrypoint: PUBLIC_UMAMI_WEBSITE_ID n'est pas un UUID en minuscules." >&2
    exit 1
fi

# apiUrl vide = meme origine : nginx relaie /api/. Une origine absolue casserait le site servi sous
# tout autre nom (www, second domaine de CADDY_DOMAINS, 127.0.0.1) : `connect-src 'self'`.
mkdir -p /tmp/runtime
umask 022
printf '{"apiUrl":"","siteUrl":"%s","environment":"%s","umamiWebsiteId":"%s"}\n' \
    "$site_url" "$environment" "$umami" > /tmp/runtime/config.json.tmp
mv /tmp/runtime/config.json.tmp /tmp/runtime/config.json

exec nginx -g 'daemon off;'
