# Image du front Angular/Ionic, servie par nginx, qui relaie aussi /api/ vers l'API du projet.
#
#   docker build -f docker/web/Dockerfile -t dbd-recap/web .
#
# Contexte = RACINE du depot (docker/web/* vit hors de front/).
# « Build once » : AUCUNE URL ni identifiant d'environnement dans l'image ; l'entrypoint ecrit
# config.json au demarrage. Les visuels (media/, copies derivees du fonds de dbd-assets, Git LFS)
# sont les memes partout (ADR 0016).

FROM node:22-alpine AS build
WORKDIR /app

# Manifestes d'abord : tant que package-lock.json ne bouge pas, `npm ci` sort du cache.
COPY front/package.json front/package-lock.json ./
RUN npm ci

# Sources par un tampon nettoye : un node_modules/, dist/, .angular/ ou android/ du poste
# Windows ecraserait les dependances Alpine ou polluerait la sortie.
COPY front/ /staging-src/
RUN rm -rf /staging-src/node_modules /staging-src/dist /staging-src/.angular \
           /staging-src/android /staging-src/ios /staging-src/www \
    && cp -a /staging-src/. ./ \
    && rm -rf /staging-src

# Le builder « application » ecrit dans <outputPath.base>/browser (front/angular.json :
# dist/front). Echec franc si l'index manque, plutot qu'une image nginx vide revelee en
# production. Le config.json de developpement (public/) est retire : l'entrypoint ecrit le sien.
ARG WEB_DIST=dist/front/browser
RUN npm run build \
    && if [ ! -f "$WEB_DIST/index.html" ]; then echo "ERREUR: $WEB_DIST/index.html absent (outputPath d'angular.json ?)." >&2; exit 1; fi \
    && mkdir -p /web-root && cp -a "$WEB_DIST"/. /web-root/ \
    && rm -f /web-root/config.json \
    && chmod -R go+rX,go-w /web-root

FROM nginx:1.31-alpine AS runtime
# Page de demonstration retiree : elle masquerait une copie de build ratee.
RUN rm -rf /usr/share/nginx/html/* /etc/nginx/conf.d/* \
    && mkdir -p /etc/nginx/snippets
# Un checkout sans Git LFS ne laisse que des pointeurs texte de 130 octets, que nginx servirait
# en 200 : le build refuse un dossier sans visuel ou contenant un seul pointeur.
COPY media/ /srv/media/
RUN if [ -z "$(find /srv/media -type f -name '*.webp' | head -n 1)" ]; then \
        echo "ERREUR: media/ ne contient aucun visuel." >&2; exit 1; \
    fi \
    && if find /srv/media -type f -size -1024c -exec grep -l '^version https://git-lfs' {} + | grep -q .; then \
        echo "ERREUR: media/ contient des pointeurs Git LFS (checkout sans lfs: true ?)." >&2; exit 1; \
    fi \
    && chmod -R go+rX,go-w /srv/media
COPY docker/web/nginx.conf /etc/nginx/nginx.conf
COPY docker/web/default.conf /etc/nginx/conf.d/default.conf
COPY docker/web/security-headers.conf /etc/nginx/snippets/security-headers.conf
COPY docker/web/entrypoint.sh /usr/local/bin/entrypoint.sh
COPY --from=build /web-root/ /usr/share/nginx/html/
# Bit executable et fins de ligne : un clone Windows (core.autocrlf) livrerait « /bin/sh\r ».
RUN sed -i 's/\r$//' /usr/local/bin/entrypoint.sh \
    && chmod 0755 /usr/local/bin/entrypoint.sh \
    && chmod -R go+rX,go-w /etc/nginx /usr/share/nginx/html

# Non-root : 101 = nginx dans l'image. Port 8080 (> 1024) : aucune capacite requise, et le
# conteneur tourne en lecture seule avec /tmp en tmpfs (pid, tampons, config.json).
USER 101:101
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=5s --start-period=10s --retries=3 \
    CMD wget --quiet --output-document=/dev/null http://127.0.0.1:8080/healthz || exit 1
# nginx draine les connexions sur SIGQUIT ; SIGTERM le tue net.
STOPSIGNAL SIGQUIT
ENTRYPOINT ["/usr/local/bin/entrypoint.sh"]
