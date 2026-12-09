# Architecture

Vue d'ensemble de DBD Patch Recap. Les décisions sont argumentées dans les [ADR](adr/README.md),
le contrat HTTP dans [api.md](api.md), le schéma et la chaîne d'ingestion dans
[donnees.md](donnees.md).

```
Steam ISteamNews ─► worker (.NET) ─► PostgreSQL ◄─ api (.NET, lecture seule) ◄─ web (nginx) ◄─ edge Caddy (infra-vps)
                    collecte,                        /api/*                      Angular + Ionic          ▲
                    archive brute,                                               /config.json             │ https://<site>/api/*
                    analyse                                                      /media (dev seulement)   │
                                                                application de bureau (Tauri) ────────────┘
```

L'application de bureau embarque le même front ; elle joint l'API par le relais du site, depuis
l'origine `https://tauri.localhost` ([ADR 0014](adr/0014-bureau-tauri.md)).

## Dépôt

| Chemin | Contenu |
|---|---|
| `back/` | Solution .NET `DbdPatchRecap.slnx` (net10.0) |
| `back/src/DbdPatchRecap.Domain` | Entités, énumérations, règles pures (versions, intervalles) |
| `back/src/DbdPatchRecap.Ingestion` | Collecte Steam, identification des titres, analyse BBCode, rôle, catégorie, nature, rattachement aux éléments, états complets. Sans accès base |
| `back/src/DbdPatchRecap.Infrastructure` | EF Core + Npgsql, `DbContext`, migrations, chargement du référentiel, persistance des résultats d'analyse |
| `back/src/DbdPatchRecap.Api` | ASP.NET Core minimal APIs, tranches verticales `Features/<X>` |
| `back/src/DbdPatchRecap.Worker` | Generic host : collecte périodique, `reparse`, `import-file` |
| `back/tests/*` | xUnit ; `Ingestion.Tests` sur fixtures réelles, `Api.Tests` sur PostgreSQL Testcontainers |
| `front/` | Angular 22 standalone + Ionic 9 (mode `md`) + Capacitor 8 |
| `front/desktop/` | Coquille de bureau Tauri 2 (Rust) : fenêtre, garde de navigation, mises à jour |
| `docker/` | Dockerfiles `back` (api, worker, efbundle) et `web` (nginx) |
| `compose*.yaml` | Socle, développement local, déploiement, calques facultatifs |
| `scripts/delivery/` | Livraison SSH vers le VPS |
| `scripts/desktop/` | Livraison de l'application de bureau : configuration du canal, signature, manifeste |
| `tools/catalog/` | Génération de `catalog.seed.json` depuis le fonds `dbd-assets` |
| `design/charte/` | Charte graphique et maquette, source du thème du front |

## Exécution locale

| Service | Adresse |
|---|---|
| Front (nginx, image de production) | http://localhost:4310 |
| API | http://localhost:8210 |
| PostgreSQL | `localhost:55433` |

Commandes dans le [README](../README.md#démarrer-en-local).

Le port 8210 n'existe qu'en développement (`compose.override.yaml`). En environnement servi,
`compose.deploy.yaml` ne publie que `web` : l'API n'est jamais exposée directement, `/api/` passe
toujours par nginx, qui pose les en-têtes de sécurité (`docker/web/security-headers.conf` : CSP,
HSTS, `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`, `Permissions-Policy`).
L'API n'en pose aucun, volontairement : `add_header` s'ajoute sans remplacer, un middleware les
doublerait. Exposer l'API sans nginx exigerait de les porter dans l'API. nginx ne filtre pas les
méthodes : l'API répond elle-même `405` `method-not-allowed` avec `Allow: GET, HEAD`. Seules
exceptions, ce que nginx refuse avant de relayer, avec sa page d'erreur HTML par défaut (en-têtes
de sécurité compris, sans `code` ni `Allow`) : `TRACE` (`405`) et une requête mal formée, par
exemple un encodage `%` invalide (`400`).

## Configuration

| Clé | Service | Rôle |
|---|---|---|
| `ConnectionStrings__Default` | api, worker, migrate | Chaîne Npgsql. En développement, le propriétaire de la base pour les trois. En environnement servi (`compose.deploy.yaml`) : rôle `dbd_recap_api` (SELECT seul) pour l'API, `Maximum Pool Size=10` ; rôle `dbd_recap_worker` (SELECT, INSERT, UPDATE, DELETE, ni DDL ni superutilisateur) pour le worker, pool 4 ; le propriétaire reste à `migrate`. Mots de passe : `API_DB_PASSWORD`, `WORKER_DB_PASSWORD` (voir [devops/SECRETS.md](devops/SECRETS.md)) |
| `Cors__AllowedOrigins` | api | Origines autorisées, séparées par des virgules (Capacitor : `https://localhost`, `capacitor://localhost` ; bureau : `https://tauri.localhost`) |
| `ForwardedHeaders__CloudflareClientIp` | api | Booléen, faux par défaut. Vrai (posé par `compose.cloudflare.yaml` seul) : l'adresse du client vient de `CF-Connecting-IP` au lieu de `X-Forwarded-For` ; sûr uniquement sous la garde `origine-cloudflare` de l'edge. Pairs acceptés pour les en-têtes relayés : réseaux privés Docker seulement |
| `RateLimit__PermitLimit`, `RateLimit__WindowSeconds` | api | Fenêtre fixe par adresse cliente sur `/api` (`120` requêtes par `60` s) |
| `Media__Enabled` | api | Émet les URL `/media/…`, vrai partout (ADR 0016) |
| `Coverage__FloorVersion`, `Coverage__KnownGaps` | api | Plancher de couverture (`6.0.1`) et trous connus (`9.3.1`) |
| `Ingestion__SteamAppId`, `Ingestion__IntervalMinutes`, `Ingestion__UserAgent` | worker | Collecte (`381210`, `60`) |
| `Worker__HeartbeatPath` | worker | Fichier touché toutes les 30 s, lu par le healthcheck |
| `Worker__DatabaseAttempts` | worker | Tentatives d'attente de la base au démarrage (`30`) |
| `Observability__Environment`, `Observability__Version` | api, worker | Étiquettes des journaux |

## Principes

- **Le brut fait foi.** Toute donnée structurée se régénère depuis l'archive des notes.
- **Ne jamais deviner.** Nature, rattachement, état avant/après : une inconnue reste affichée
  comme telle (« Non classée », « Aucun texte complet publié avant la période »).
- **API en lecture seule**, sous un rôle PostgreSQL sans droit d'écriture en environnement servi ;
  le worker écrit sous son propre rôle (DML seul), le propriétaire n'est utilisé que par `migrate`.
- **Écritures d'ingestion sérialisées et atomiques.** `ingest-once`, `import-file` et `reparse`
  archivent et rejouent en une transaction sous `pg_advisory_xact_lock` : les lecteurs voient l'état
  précédent jusqu'à la validation ([ingestion/exploitation.md](ingestion/exploitation.md)).
- **Visuels de Behaviour** : copies WebP dérivées du fonds, sous Git LFS dans `media/`, servies
  par l'image web (ADR 0016) ; les originaux restent dans `dbd-assets`.
