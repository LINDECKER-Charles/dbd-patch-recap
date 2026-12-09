# DBD Patch Recap

Récapitulatif des changements de *Dead by Daylight* sur un intervalle de temps choisi, et
historique consultable de tout ce qui a bougé dans le jeu depuis sa sortie.

Le cas d'origine : on lâche le jeu quelques mois, plusieurs chapitres, mid-chapters et hotfixes
passent, et au retour il faut relire une dizaine de patch notes pour savoir ce qui a changé.
L'application répond en une vue à la question « qu'est-ce qui a changé depuis ma dernière
partie ? », puis permet de remonter l'historique d'un perk, d'un killer ou d'une map.

## État

MVP implémenté : collecte et analyse des notes Steam (worker .NET), API en lecture seule,
front Angular + Ionic (récapitulatif par intervalle, vue état net et vue chronologique,
chronologie des patchs, fiche élément, recherche), application de bureau Windows (Tauri), images
Docker et chaîne de livraison. En
production sur [deadbydaylight-patch.com](https://deadbydaylight-patch.com) ; l'application de
bureau est dans les [releases](https://github.com/LINDECKER-Charles/dbd-patch-recap/releases). Les
visuels de Behaviour sont servis depuis l'image web ([ADR 0016](docs/adr/0016-visuels-servis.md)).
Architecture : [docs/architecture.md](docs/architecture.md).

## Stack retenue

| Couche | Technologie |
|---|---|
| Front | Angular + Ionic, empaqueté mobile par Capacitor (prioritaire) et bureau Windows par Tauri |
| API et ingestion | .NET (ASP.NET Core) |
| Persistance | PostgreSQL |

## Démarrer en local

Prérequis : Docker et Git LFS (`git lfs install`, puis `git lfs pull` si le clone a précédé
l'installation) : les visuels de `media/` entrent dans l'image web.

```bash
cp -n .env.example .env                  # valeurs de développement, non secrètes
docker compose build                     # images api (avec le bundle de migrations), worker, web
docker compose up -d --wait postgres
docker compose run --rm migrate          # schéma et extensions
docker compose up -d --wait              # api, worker (référentiel puis collecte Steam), web
```

| Adresse | Contenu |
|---|---|
| http://localhost:4310 | Application (nginx, image de production), `/api` relayé |
| http://localhost:8210 | API directe, OpenAPI et Scalar en Development |
| `127.0.0.1:55433` | PostgreSQL (`dbd_recap`, mot de passe de `.env.example`) |

Commandes en Bash (Git Bash sous Windows). Collecte immédiate : `docker compose run --rm worker
ingest-once` ; migrer, réanalyser, importer un fichier, restaurer :
[docs/devops/EXPLOITATION.md](docs/devops/EXPLOITATION.md). Développement hors conteneurs :
[back/README.md](back/README.md) et [front/README.md](front/README.md).

## Déployer

Sur le VPS partagé, derrière l'edge Caddy d'infra-vps, en piles `dbd-recap-staging` et
`dbd-recap-prod` ([ADR 0009](docs/adr/0009-hebergement.md)). Les images sont construites une
fois par la CI GitHub Actions, livrées en staging à chaque push sur `dev`, puis promues en
production sans reconstruction par la fusion manuelle `test → main`. Relivrer la prod sans
nouvelle version (dotenv modifié, livraison ratée) : `gh workflow run ci.yml --ref main`.

Rien n'est publié à ce jour. Avant le premier déploiement : dépôt distant, domaine et DNS, clé
SSH de CI, dotenv servis dans le coffre et secrets GitHub, listés dans
[docs/devops/SECRETS.md](docs/devops/SECRETS.md). Chaîne de livraison, calques Compose, veille
des stagings et retour arrière : [docs/devops/EXPLOITATION.md](docs/devops/EXPLOITATION.md).

## Application de bureau

Le même front dans une coquille Tauri 2 (`front/desktop`), pour Windows
([ADR 0014](docs/adr/0014-bureau-tauri.md)). Prérequis : Rust (rustup installe la chaîne fixée
par `front/desktop/rust-toolchain.toml`) et WebView2, présent sur Windows 10 et 11.

```bash
cd front
npm run desktop:dev      # fenêtre sur `ng serve`, rechargement à chaud
npm run desktop:build    # installeur de la variante de développement, branchée sur la pile locale
```

Les variantes staging et production ne se construisent que dans la CI, après chaque déploiement :
la prerelease `desktop-staging` suit `dev`, la release `vX.Y.Z` suit la production et n'est
publiée qu'une fois par version de `front/package.json`. Les installations se mettent à jour
d'elles-mêmes depuis la release de leur canal. Chaîne et clés :
[docs/devops/EXPLOITATION.md](docs/devops/EXPLOITATION.md#application-de-bureau).

## Contribuer

Issues et PR vers `dev` : [guide de contribution](.github/CONTRIBUTING.md),
[code de conduite](.github/CODE_OF_CONDUCT.md), [aide](.github/SUPPORT.md). Une faille de
sécurité se signale en privé : [politique de sécurité](.github/SECURITY.md).

Code publié tous droits réservés. *Dead by Daylight* et ses visuels appartiennent à Behaviour
Interactive ; ce projet n'est ni affilié à Behaviour Interactive ni approuvé par elle.

## Documentation

| Page | Contenu |
|---|---|
| [Cadrage](docs/cadrage.md) | Problème, cas d'usage, exigences, modèle de domaine, architecture visée, questions ouvertes, feuille de route |
| [Sources de données](docs/sources-de-donnees.md) | Où trouver les patch notes depuis la fermeture des forums officiels, et à quelles conditions |
| [Charte graphique](design/charte/project/README.md) | Couleurs, typographie, formes, iconographie et composants de l'application, tirés du site officiel ; jetons dans `tokens.json`, styles de référence dans `components/bundle.css` |
| [Maquette locale](design/charte/maquette/README.md) | Écrans mobiles, états, charte visuelle et catalogue détaillé du fonds trié, générés en une page HTML à ouvrir depuis le disque |
