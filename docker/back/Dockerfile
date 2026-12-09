# syntax=docker/dockerfile:1.19
# Images .NET de DBD Patch Recap : une seule recette, deux cibles finales.
#
#   docker build -f docker/back/Dockerfile --target api    -t dbd-recap/api .
#   docker build -f docker/back/Dockerfile --target worker -t dbd-recap/worker .
#
# Contexte = RACINE du depot. L'arborescence du depot est reproduite sous /source :
#   - back/global.json, back/Directory.Build.props et le .editorconfig racine vivent au-dessus des
#     .csproj ; sans eux le SDK retomberait sur ses defauts (TFM, analyseurs,
#     TreatWarningsAsErrors) sans le dire ;
#   - DbdPatchRecap.Infrastructure embarque tools/catalog/catalog.seed.json par un chemin relatif
#     (CatalogSeedPath), DbdPatchRecap.Api tools/catalog/icons.seed.json (GameIconsPath) : ils
#     doivent se resoudre ici comme dans le depot.
# DbdPatchRecap.Infrastructure porte le DbContext et les migrations ; DbdPatchRecap.Api, qui
# reference Microsoft.EntityFrameworkCore.Design, sert de projet de demarrage au bundle.

ARG RUNTIME_IDENTIFIER=linux-x64

FROM mcr.microsoft.com/dotnet/sdk:10.0-noble AS build
ARG RUNTIME_IDENTIFIER
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1
WORKDIR /source/back

# Etape 1 : ce qui decrit les DEPENDANCES seulement. Tant qu'aucun .csproj ne bouge, le restore
# est rejoue depuis le cache de couches. Le manifeste d'outils epingle dotnet-ef sur la version
# d'EF Core du depot : un outil en avance sur les assemblies refuse d'ouvrir le modele.
COPY .editorconfig /source/
COPY back/global.json back/Directory.Build.props ./
COPY back/.config/dotnet-tools.json .config/
# Une ligne par projet de back/src (COPY --parents n'existe pas en dockerfile:1.19 stable) : un
# projet ajoute a la solution s'ajoute ici, sinon le restore echoue.
COPY back/src/DbdPatchRecap.Domain/DbdPatchRecap.Domain.csproj src/DbdPatchRecap.Domain/
COPY back/src/DbdPatchRecap.Ingestion/DbdPatchRecap.Ingestion.csproj src/DbdPatchRecap.Ingestion/
COPY back/src/DbdPatchRecap.Infrastructure/DbdPatchRecap.Infrastructure.csproj src/DbdPatchRecap.Infrastructure/
COPY back/src/DbdPatchRecap.Api/DbdPatchRecap.Api.csproj src/DbdPatchRecap.Api/
COPY back/src/DbdPatchRecap.Worker/DbdPatchRecap.Worker.csproj src/DbdPatchRecap.Worker/
RUN dotnet restore src/DbdPatchRecap.Api/DbdPatchRecap.Api.csproj --runtime "${RUNTIME_IDENTIFIER}" \
    && dotnet restore src/DbdPatchRecap.Worker/DbdPatchRecap.Worker.csproj --runtime "${RUNTIME_IDENTIFIER}" \
    && dotnet tool restore

# Etape 2 : les sources, par un tampon nettoye. Un bin/ ou obj/ du poste Windows porte un
# project.assets.json aux chemins Windows : recopie sur le restore, il casse `--no-restore`.
# Les projets de tests restent hors de l'image : la CI les joue, l'artefact ne les porte pas.
COPY tools/catalog/catalog.seed.json tools/catalog/icons.seed.json /source/tools/catalog/
COPY back/src/ /staging-src/
RUN find /staging-src -type d \( -name bin -o -name obj \) -prune -exec rm -rf {} + \
    && cp -a /staging-src/. src/ \
    && rm -rf /staging-src

RUN dotnet publish src/DbdPatchRecap.Api/DbdPatchRecap.Api.csproj --configuration Release \
        --runtime "${RUNTIME_IDENTIFIER}" --self-contained false --no-restore --output /out/api \
    && dotnet publish src/DbdPatchRecap.Worker/DbdPatchRecap.Worker.csproj --configuration Release \
        --runtime "${RUNTIME_IDENTIFIER}" --self-contained false --no-restore --output /out/worker

# Etape 3 : le bundle de migrations, executable autonome qui applique les migrations compilees a
# une chaine de connexion. `dotnet ef` n'existe pas dans l'image d'execution et le SDK n'a rien a
# faire sur le VPS. Aucune base n'est jointe ici : la fabrique design-time ne resout la chaine
# (ConnectionStrings__Default) qu'a l'execution.
RUN dotnet ef migrations bundle \
        --project src/DbdPatchRecap.Infrastructure/DbdPatchRecap.Infrastructure.csproj \
        --startup-project src/DbdPatchRecap.Api/DbdPatchRecap.Api.csproj \
        --configuration Release --target-runtime "${RUNTIME_IDENTIFIER}" \
        --output /out/api/efbundle --force

# Les modes de la copie de travail traversent COPY, `cp -a` et le publish : construite sous un
# umask 0077, l'image livrerait un appsettings.json illisible par $APP_UID, et le service
# mourrait au demarrage. Lecture pour tous, ecriture au seul proprietaire.
RUN chmod -R go+rX,go-w /out

# curl n'est pas dans l'image aspnet : il sert au HEALTHCHECK, executable par l'utilisateur final.
# Pas d'image chiseled : sans shell ni curl, aucune sonde de conteneur ne tournerait.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble AS api
USER root
RUN apt-get update \
    && apt-get install --yes --no-install-recommends ca-certificates curl \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /out/api/ /app/
LABEL org.opencontainers.image.title="dbd-recap-api"
# Kestrel en clair sur 8080 : TLS termine par l'edge, nginx relaie dans le reseau du projet.
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
# APP_UID (1654) vient de l'image de base : jamais root.
USER $APP_UID
HEALTHCHECK --interval=30s --timeout=5s --start-period=30s --retries=3 \
    CMD curl --fail --silent --show-error --output /dev/null http://127.0.0.1:8080/health/live
# Kestrel traite SIGTERM comme un arret gracieux ; fige pour qu'une autre base ne change rien.
STOPSIGNAL SIGTERM
ENTRYPOINT ["dotnet", "DbdPatchRecap.Api.dll"]

# Worker d'ingestion (generic host, aucun port). find et grep de noble servent la sonde.
FROM mcr.microsoft.com/dotnet/runtime:10.0-noble AS worker
WORKDIR /app
COPY --from=build /out/worker/ /app/
LABEL org.opencontainers.image.title="dbd-recap-worker"
USER $APP_UID
HEALTHCHECK --interval=60s --timeout=5s --start-period=60s --retries=3 \
    CMD find /tmp/dbd-recap-worker.alive -mmin -3 2>/dev/null | grep -q .
STOPSIGNAL SIGTERM
ENTRYPOINT ["dotnet", "DbdPatchRecap.Worker.dll"]
