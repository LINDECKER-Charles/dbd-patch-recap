# Back — DBD Patch Recap

Solution .NET `DbdPatchRecap.slnx` (net10.0). Contrat HTTP : [docs/api.md](../docs/api.md) ;
schéma et chaîne d'ingestion : [docs/donnees.md](../docs/donnees.md).

## Structure

| Projet | Rôle | Dépend de |
|---|---|---|
| `src/DbdPatchRecap.Domain` | Entités, énumérations (texte kebab-case via `EnumText`), `GameVersion`, intervalle (`RecapIntervalRule`), `NameNormalizer` | — |
| `src/DbdPatchRecap.Ingestion` | Modèle d'analyse (`Model/Parsed*`), ports (`ISteamNewsClient`, `ITitleClassifier`, `INoteParser`, `IIngestionStore`, `IIngestionPipeline`), `RunJournal`. Sans accès base | Domain |
| `src/DbdPatchRecap.Infrastructure` | `RecapDbContext` (Npgsql, snake_case), migrations, `EfIngestionStore`, `CatalogSeeder`, `IDataVersionReader` | Domain, Ingestion |
| `src/DbdPatchRecap.Api` | Minimal APIs, tranches `Features/<X>`, `Hosting/` (CORS, limitation par IP, compression, en-têtes relayés, santé, ProblemDetails, JSON) | Infrastructure |
| `src/DbdPatchRecap.Worker` | Generic host : battement, référentiel, collecte, commandes ponctuelles | Infrastructure, Ingestion |
| `tests/DbdPatchRecap.Ingestion.Tests` | Règles pures et fixtures Steam réelles (`Fixtures/steam`) | |
| `tests/DbdPatchRecap.Api.Tests` | PostgreSQL 18 Testcontainers (Docker requis), une base par collection, tables vidées avant chaque test | |

Le référentiel `tools/catalog/catalog.seed.json` est embarqué dans l'Infrastructure depuis son
emplacement (propriété MSBuild `CatalogSeedPath`, surchargeable), jamais recopié.

## Commandes

Depuis `back/` :

```bash
dotnet tool restore                                   # dotnet-ef 10.0.15 (outil local)
dotnet build DbdPatchRecap.slnx                       # 0 avertissement exigé
dotnet test DbdPatchRecap.slnx                        # Docker démarré pour Api.Tests
dotnet format DbdPatchRecap.slnx --verify-no-changes

# Schéma (jamais au démarrage de l'API) ; la chaîne vient de ConnectionStrings__Default,
# à défaut la base locale de compose.override.yaml (localhost:55433).
dotnet ef database update --project src/DbdPatchRecap.Infrastructure --startup-project src/DbdPatchRecap.Api
dotnet ef migrations add <Nom> --project src/DbdPatchRecap.Infrastructure --startup-project src/DbdPatchRecap.Api --output-dir Persistence/Migrations
dotnet ef migrations script --idempotent --project src/DbdPatchRecap.Infrastructure --startup-project src/DbdPatchRecap.Api

dotnet run --project src/DbdPatchRecap.Api            # http://localhost:8210, OpenAPI + Scalar en Development
dotnet run --project src/DbdPatchRecap.Worker -- seed-catalog
```

Commandes du worker (premier argument, `run` par défaut) : `run`, `ingest-once`,
`import-file <chemin>`, `reparse`, `seed-catalog`. Codes de sortie : 0 succès, 1 échec, 2 usage,
3 pipeline d'ingestion non enregistré, 4 base injoignable. Chaque commande d'écriture est
journalisée dans `ingestion_runs` ; une exécution qui a modifié des données (`changed_data`)
fait avancer la version des données, base des `ETag` de l'API.

## Configuration

| Clé | Hôte | Défaut |
|---|---|---|
| `ConnectionStrings__Default` | api, worker, outillage EF | vide (requis) ; `appsettings.Development.json` vise `localhost:55433` |
| `Cors__AllowedOrigins` | api | vide : origines de développement (`CorsSetup.DevelopmentOrigins`) |
| `Coverage__FloorVersion`, `Coverage__KnownGaps__0` | api | `6.0.1`, `["9.3.1"]` |
| `Media__Enabled` | api | `false` |
| `RateLimit__PermitLimit`, `RateLimit__WindowSeconds` | api | `120` requêtes par `60` s et par adresse (IPv6 : par /64) |
| `Observability__Environment`, `Observability__Version` | api, worker | `development`, `local` |
| `Ingestion__SteamAppId`, `Ingestion__IntervalMinutes`, `Ingestion__UserAgent` | worker | `381210`, `60`, générique |
| `Worker__HeartbeatPath`, `Worker__DatabaseAttempts` | worker | `/tmp/dbd-recap-worker.alive` (vide en Development), `30` |
