# Secrets et prérequis de publication

Le dépôt est public et l'application servie sous `deadbydaylight-patch.com` (staging sous
`test.`). Cette page liste ce que la chaîne exige, **par nom**. Aucune valeur ne s'écrit ici
ni dans le dépôt : les dotenv réels vivent dans le coffre (SOPS + age), projet
`dbd-auto-recap-patch`, et les secrets GitHub s'en dérivent, jamais l'inverse.

Le fonctionnement de la chaîne (calques Compose, livraison, promotion) est décrit dans
[EXPLOITATION.md](EXPLOITATION.md).

## Secrets GitHub du dépôt

| Secret | Requis | Contenu |
|---|:---:|---|
| `STAGING_SSH_KEY` | oui | Clé privée ed25519 **dédiée à la CI** (fichier entier) ; sa clé publique figure dans les `authorized_keys` du VPS |
| `STAGING_SSH_KNOWN_HOSTS` | oui | Ligne `known_hosts` du VPS, comparée à une empreinte connue avant d'être posée |
| `STAGING_HOST` | oui | IP ou FQDN du VPS |
| `STAGING_SSH_USER` | non | `root` par défaut ; sinon un compte du groupe `docker` qui peut écrire `STAGING_PATH` et lancer `python3` |
| `STAGING_PATH` | oui | Dossier de la pile sur l'hôte, `/opt/dbd-recap-staging` |
| `ENV_STAGING` | oui | Dotenv complet de staging (modèle [`.env.staging.example`](../../.env.staging.example)) |
| `PROD_SSH_KEY`, `PROD_SSH_KNOWN_HOSTS`, `PROD_HOST`, `PROD_SSH_USER` | oui (sauf `PROD_SSH_USER`) | Mêmes valeurs que staging si c'est le même VPS |
| `PROD_PATH` | oui | `/opt/dbd-recap-prod`, distinct de staging |
| `ENV_PROD` | oui | Dotenv complet de production (modèle [`.env.prod.example`](../../.env.prod.example)) |
| `DESKTOP_SIGNING_ENV_STAGING`, `DESKTOP_SIGNING_ENV_PROD` | si bureau | Dotenv `.env.desktop-staging` / `.env.desktop-prod` du coffre, une seule clé : `TAURI_SIGNING_PRIVATE_KEY`, clé privée de mise à jour du canal. Requis dès que `DESKTOP_UPDATER_PUBKEY` est posée dans le dotenv du même canal |
| `ANDROID_SIGNING_ENV_STAGING` | si APK de test | Dotenv `.env.android-staging` du coffre : clé de signature **stable** de l'APK de staging (format au prérequis 11). Absent : aucun APK n'est livré, sans échec |
| `GITHUB_TOKEN` | auto | Fourni par Actions, ne pas créer |

Aucune variable GitHub n'est nécessaire : le propriétaire du registre se déduit à l'exécution
(`ghcr.io/<propriétaire en minuscules>/dbd-recap`). Il n'y a ni `ACME_EMAIL` ni `ENV_TEST` :
le TLS appartient à l'edge d'infra-vps, et les tests démarrent leur propre PostgreSQL
(Testcontainers).

## Dotenv par environnement

| Fichier (racine, ignoré par git) | Projet Compose | Secret GitHub |
|---|---|---|
| `.env` | `dbd-recap` (poste de développement) | — |
| `.env.staging` | `dbd-recap-staging` | `ENV_STAGING` |
| `.env.prod` | `dbd-recap-prod` | `ENV_PROD` |
| `.env.desktop-staging` | — (signature de l'installeur) | `DESKTOP_SIGNING_ENV_STAGING` |
| `.env.desktop-prod` | — (signature de l'installeur) | `DESKTOP_SIGNING_ENV_PROD` |
| `.env.android-staging` | — (signature de l'APK de test) | `ANDROID_SIGNING_ENV_STAGING` |

`.env` se crée depuis [`.env.example`](../../.env.example), qui ne porte que des valeurs de
développement non secrètes. Les deux autres se construisent dans le coffre.

| Clé | staging | prod | Nature |
|---|:---:|:---:|---|
| `COMPOSE_PROJECT_NAME` | oui | oui | `dbd-recap-staging` / `dbd-recap-prod`. **Ne jamais renommer** : le volume `pgdata` serait neuf et vide ; la livraison le refuse |
| `REGISTRY`, `IMAGE_TAG` | oui | oui | Repli d'une commande manuelle sur l'hôte ; la livraison impose les digests (`*_IMAGE`) |
| `CADDY_DOMAINS`, `PUBLIC_SITE_URL` | oui | oui | `test.<domaine>` / `<domaine>`, et l'URL HTTPS correspondante |
| `PUBLIC_SITE_ENVIRONMENT` | oui | oui | `staging` / `production` (écrit dans `/config.json`) |
| `POSTGRES_USER`, `POSTGRES_DB` | oui | oui | `dbd_recap` |
| `POSTGRES_PASSWORD` | **secret** | **secret** | Propriétaire de la base (superutilisateur créé par l'image) : `migrate` seul en environnement servi. `[A-Za-z0-9_-]{16,}`, une valeur par environnement |
| `API_DB_PASSWORD` | **secret** | **secret** | Rôle de lecture `dbd_recap_api` de l'API. Même format, différent du propriétaire |
| `WORKER_DB_PASSWORD` | **secret** | **secret** | Rôle `dbd_recap_worker` du worker (lecture et écriture des données, ni DDL ni superutilisateur). Même format, différent des deux autres |
| `CORS_ORIGINS` | oui | oui | Origines des applications Capacitor et de l'application de bureau (`https://localhost,capacitor://localhost,ionic://localhost,https://tauri.localhost`). La livraison du bureau refuse une liste sans `https://tauri.localhost`, celle de l'APK une liste sans `https://localhost` |
| `DESKTOP_UPDATER_PUBKEY` | facultatif | facultatif | Clé **publique** de mise à jour du bureau (`.key.pub` de `tauri signer generate`), une par canal. Vide : aucun installeur livré sur ce canal |
| `INGESTION_INTERVAL_MINUTES` | oui | oui | `60` |
| `UMAMI_WEBSITE_ID`, `UMAMI_SITE_DOMAIN` | — | facultatif | Mesure d'audience ; UUID v4 en minuscules, généré **une fois**, jamais changé ni recopié en staging |
| `BACKUP_ROLE_PASSWORD` | — | facultatif, **secret** | Rôle `dbd_recap_sauvegarde` ; même valeur que `SAUVEGARDE_DBDRECAP_MOT_DE_PASSE` d'infra-vps |
| `CLOUDFLARE_ORIGIN_ONLY` | — | facultatif | `true` seulement si le domaine de prod est proxifié par Cloudflare, et alors **obligatoire** : sans lui, l'API limite le débit par nœud Cloudflare (tous les visiteurs d'un POP partagent 120 requêtes par minute) |
| `METRICS_ENABLED` | facultatif | facultatif | Vide ou `false`. `true` est refusé par la livraison tant que l'API ne sert pas `/metrics` |

Une clé facultative vide laisse son calque absent, sans erreur. La livraison pose elle-même
`COMPOSE_FILE`, `API_IMAGE`, `WORKER_IMAGE`, `WEB_IMAGE`, `APPLICATION_VERSION`,
`OBSERVABILITY_ENVIRONMENT` et `STACK_SUBNET` : inutile de les déclarer, une valeur du dotenv
est remplacée. `STACK_SUBNET` fige le réseau privé de la pile hors des plages que Docker
distribue, épuisées sur l'hôte mutualisé : `10.233.1.0/24` en staging, `10.233.2.0/24` en prod.

### Construire un dotenv servi

Depuis Git Bash, à la racine du dépôt (exemple pour staging, identique pour prod) :

```bash
cp .env.staging.example .env.staging
# Renseigner les valeurs non secrètes (domaine, propriétaire du registre) ; retirer les trois
# lignes <secret>, que le coffre va générer.
coffre importer dbd-auto-recap-patch .env.staging
coffre generer dbd-auto-recap-patch .env.staging POSTGRES_PASSWORD
coffre generer dbd-auto-recap-patch .env.staging API_DB_PASSWORD
coffre generer dbd-auto-recap-patch .env.staging WORKER_DB_PASSWORD
coffre deployer dbd-auto-recap-patch          # copie locale à jour
gh secret set ENV_STAGING < .env.staging
```

- Les valeurs générées (hexadécimal, 32 octets) respectent le format exigé par la livraison.
- Toujours pousser un secret GitHub depuis Bash, par redirection de fichier : un tube PowerShell
  ajoute un BOM et des CRLF (la livraison retire les `\r`, pas le BOM).
- Sous Git Bash, jamais un chemin en argument (`gh secret set STAGING_PATH -b /opt/…`) : MSYS le
  réécrit en `C:/Program Files/Git/opt/…` et la livraison refuse `DEPLOY_PATH`. Passer la valeur
  sur stdin : `printf '%s' /opt/dbd-recap-staging | gh secret set STAGING_PATH`.
- Modifier un dotenv servi = modifier le coffre, `coffre deployer`, puis `gh secret set` de
  nouveau. Le changement s'applique à la livraison suivante : en staging, le prochain push sur
  `dev` ; en prod, une livraison forcée, sans attendre de nouvelle version :
  `gh workflow run ci.yml --ref main` (ou « Run workflow » sur `main`). Les mêmes digests sont
  relivrés avec le nouveau dotenv.
- **Rotation d'un mot de passe de base.** La livraison repose chaque rôle à partir du dotenv :
  `POSTGRES_PASSWORD` avant `migrate` (l'image ne le lit qu'à la création du cluster), ceux de
  l'API et du worker juste avant l'activation. Deux effets à attendre : Postgres est recréé
  (son environnement change), quelques secondes de coupure ; et, entre la pose des rôles et
  l'activation, l'ancienne API et l'ancien worker ne peuvent plus ouvrir de **nouvelles**
  connexions. Si la livraison échoue dans cet intervalle, la relancer.

## Prérequis de publication

1. **Dépôt GitHub.** Créer le dépôt distant, pousser `main`, créer `dev`. La CI crée `test`
   depuis `main` à la première livraison. Protéger `main` : fusion par PR seulement, sous
   condition des contrôles `tests / dotnet`, `tests / front` et `tests / infra`, que la CI
   rapporte sur toute PR vers `main`. Seule une fusion manuelle `test → main` met en production.
   Ouvrir la PR `test → main` **après** la livraison staging verte : la fusion `dev → test` que
   pousse la CI ne relance pas les contrôles d'une PR déjà ouverte (jeton du workflow) ; sinon,
   fermer puis rouvrir la PR pour les rejouer.
2. **Domaine et DNS.** Choisir le domaine. Les enregistrements A/AAAA de `test.<domaine>` et
   `<domaine>` pointent vers le VPS **avant** le premier déploiement, sinon l'émission du
   certificat échoue. Rester en « DNS only » tant que `CLOUDFLARE_ORIGIN_ONLY` n'est pas voulu.
3. **Clé SSH de CI.** `ssh-keygen -t ed25519 -f ~/.ssh/dbd_recap_deploy -N ""`. La clé privée va
   au coffre puis dans `STAGING_SSH_KEY` et `PROD_SSH_KEY` ; la clé publique dans les
   `authorized_keys` du VPS (accès au VPS sur autorisation explicite). `known_hosts` :
   `ssh-keyscan -t ed25519 <hôte>`, comparé à l'empreinte affichée par l'hôte lui-même.
4. **Dotenv.** `.env.staging` et `.env.prod` construits dans le coffre, puis `ENV_STAGING` et
   `ENV_PROD` posés (section précédente).
5. **Registre.** Le premier `push dev` crée les paquets GHCR `dbd-recap/api`, `dbd-recap/worker`
   et `dbd-recap/web`, liés au dépôt. Les garder privés : le jeton en lecture seule du job de
   livraison suffit à les tirer.
6. **Infra-vps.** Rien à faire pour l'edge, l'observabilité (journaux et cAdvisor automatiques),
   le journal d'accès ni la veille des stagings : les réseaux `edge` (et `sauvegardes` le cas
   échéant) existent déjà sur l'hôte ; la livraison vérifie leur présence et ne les crée jamais.
7. **Sauvegardes hors hôte (facultatif, prod).** Ordre imposé :
   1. `coffre generer dbd-auto-recap-patch .env.prod BACKUP_ROLE_PASSWORD`, `gh secret set ENV_PROD`,
      puis forcer une livraison de la prod (`gh workflow run ci.yml --ref main`) : Postgres rejoint `sauvegardes` sous l'alias `dbd-recap-prod-postgres`
      et la livraison pose le rôle `dbd_recap_sauvegarde` (`pg_read_all_data`, 2 connexions).
   2. PR sur infra-vps, d'un seul tenant : `dbdrecap` (sans tiret) ajouté à `SAUVEGARDE_BASES`,
      avec `SAUVEGARDE_DBDRECAP_HOTE=dbd-recap-prod-postgres`, `SAUVEGARDE_DBDRECAP_BASE=dbd_recap`,
      `SAUVEGARDE_DBDRECAP_UTILISATEUR=dbd_recap_sauvegarde` et `SAUVEGARDE_DBDRECAP_MOT_DE_PASSE`
      (même valeur, depuis le coffre) ; `'dbdrecap': 18` dans `BASES_D_APPLICATIONS` de
      `scripts/validate.sh` ; facultativement `dbdrecap` dans `BASES_ATTENDUES`.
   3. Sans ces deux étapes, la base n'est protégée que par son volume Docker.
8. **Umami (facultatif, prod).** `python3 -c 'import uuid; print(uuid.uuid4())'` une seule fois,
   posé par `coffre definir` dans `UMAMI_WEBSITE_ID`, avec `UMAMI_SITE_DOMAIN=<domaine>`, puis
   livraison forcée de la prod. Le réconciliateur d'infra-vps crée le site.
9. **Origine Cloudflare (facultatif, mais lié au proxy).** `CLOUDFLARE_ORIGIN_ONLY=true` dès que
   `dig +short <domaine>` rend des adresses Cloudflare, jamais avant (tous les visiteurs seraient
   coupés), puis livraison forcée. Le calque pose la garde d'origine de l'edge **et** fait lire
   à l'API l'adresse du visiteur dans `CF-Connecting-IP`, sûr seulement sous cette garde. Un
   domaine proxifié sans ce calque reste servi, mais sa limitation de débit vaut par nœud
   Cloudflare. Limite connue de la garde : un client IPv6 relayé par le proxy userland de Docker
   passe sous une adresse privée et peut alors choisir son `CF-Connecting-IP` (APPLICATIONS.md
   §10 d'infra-vps : vérifier l'IPv6 de l'hôte avant d'activer).
10. **Application de bureau (facultatif, par canal).** Une paire de clés **par canal** : une
    signature de staging ne doit jamais être acceptée par une installation de production. Depuis
    Git Bash, dans `front/` (exemple pour staging ; prod : `desktop-prod`, `.env.prod`,
    `DESKTOP_SIGNING_ENV_PROD`, `ENV_PROD`) :

    ```bash
    CLE="$(mktemp -d)/dbd-recap-desktop-staging.key"
    npx tauri signer generate --ci -w "$CLE"        # sans mot de passe : la clé ne vit qu'au coffre
    coffre definir dbd-auto-recap-patch .env.desktop-staging TAURI_SIGNING_PRIVATE_KEY < "$CLE"
    coffre definir dbd-auto-recap-patch .env.staging DESKTOP_UPDATER_PUBKEY < "$CLE.pub"
    rm -f "$CLE" "$CLE.pub"
    coffre deployer dbd-auto-recap-patch
    gh secret set DESKTOP_SIGNING_ENV_STAGING < ../.env.desktop-staging
    gh secret set ENV_STAGING < ../.env.staging
    ```

    Ajouter aussi `https://tauri.localhost` à `CORS_ORIGINS` du même dotenv avant le `gh secret
    set`. **Perdre la clé privée** d'un canal, c'est perdre la mise à jour automatique de toutes
    ses installations : une nouvelle paire n'est acceptée que par une réinstallation manuelle.
11. **APK Android de test (facultatif, staging seulement).** Une clé de signature **stable**, propre
    à staging, jamais réutilisée pour une production mobile. Aucune nouvelle clé dans
    `.env.staging` : l'APK reprend `PUBLIC_SITE_URL`, `PUBLIC_SITE_ENVIRONMENT` et `CORS_ORIGINS`
    (qui doit admettre `https://localhost`). Format exact de `.env.android-staging`, une ligne par
    clé :

    | Clé | Valeur |
    |---|---|
    | `ANDROID_KEYSTORE_BASE64` | Keystore PKCS12 encodé en base64 **sur une seule ligne** (`base64 -w0`) |
    | `ANDROID_KEYSTORE_PASSWORD` | Mot de passe du keystore |
    | `ANDROID_KEY_ALIAS` | Alias de la clé dans le keystore (`dbd-recap-staging`) |
    | `ANDROID_KEY_PASSWORD` | Mot de passe de la clé ; en PKCS12, le même que celui du keystore |

    Depuis Git Bash, à la racine du dépôt, JDK 21 sur le `PATH` (aucun mot de passe en argument) :

    ```bash
    DOSSIER="$(mktemp -d)" KS_PASS="$(python3 -c 'import secrets; print(secrets.token_hex(32))')"
    export KS_PASS
    keytool -genkeypair -keystore "$DOSSIER/staging.p12" -storetype PKCS12 -storepass:env KS_PASS \
      -alias dbd-recap-staging -keyalg RSA -keysize 4096 -validity 10000 \
      -dname "CN=DBD Patch Recap Staging"
    base64 -w0 "$DOSSIER/staging.p12" | coffre definir dbd-auto-recap-patch .env.android-staging ANDROID_KEYSTORE_BASE64
    printf '%s' "$KS_PASS" | coffre definir dbd-auto-recap-patch .env.android-staging ANDROID_KEYSTORE_PASSWORD
    printf '%s' "$KS_PASS" | coffre definir dbd-auto-recap-patch .env.android-staging ANDROID_KEY_PASSWORD
    printf '%s' dbd-recap-staging | coffre definir dbd-auto-recap-patch .env.android-staging ANDROID_KEY_ALIAS
    unset KS_PASS; rm -rf "$DOSSIER"
    coffre deployer dbd-auto-recap-patch
    gh secret set ANDROID_SIGNING_ENV_STAGING < .env.android-staging
    ```

    Le prochain push sur `dev` publie la préversion `apk-staging`. **Perdre cette clé** oblige
    chaque testeur à désinstaller l'APK avant d'installer le suivant ; la remplacer se fait de
    même, par les mêmes commandes.
