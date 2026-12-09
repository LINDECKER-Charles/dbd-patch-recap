# 0015 — Application Android de test, distribuée par une préversion du dépôt

## Contexte

Le cadrage vise le mobile d'abord, Android en tête, par Capacitor ([0008](0008-client.md)). Avant
toute publication sur un store, il faut pouvoir installer sur un vrai téléphone l'état exact de
staging. L'application de bureau ([0014](0014-bureau-tauri.md)) a posé la chaîne : un binaire
construit après le déploiement, sur le même commit, publié en préversion GitHub sur ce dépôt
public. Bloodborne Legendary Run produit déjà un APK de test par une chaîne semblable.

## Décision

- **Un APK de test, canal staging seulement.** Ni AAB, ni Play Store, ni canal de production : la
  production mobile reste à décider. Prerelease `apk-staging`, recréée après chaque déploiement
  staging, sur le commit de fusion déployé ; asset au nom stable `dbd-patch-recap-staging.apk`.
- **Projet natif versionné** (`front/android`, généré par `npx cap add android`) : il porte ce qui
  ne se régénère pas (canal, versions, icônes, nom affiché). Ses sorties de build, les fichiers
  que `cap sync` recopie et toute clé restent ignorés.
- **Même front, configuration `mobile`** : `environment.mobile.ts`, sans `/config.json`. L'API et
  `/media` sont joints par l'origine publique du canal (`PUBLIC_SITE_URL` du dotenv de staging),
  réécrite par la CI ; aucune URL de serveur dans le dépôt. La WebView a pour origine
  `https://localhost`, déjà admise par `CORS_ORIGINS`.
- **Identité propre** : paquet `com.lindecker.deadbydaylightrecap.staging`, nom « DBD Patch Recap
  Staging ». Il s'installe à côté d'une future version de production
  (`com.lindecker.deadbydaylightrecap`) au lieu de la remplacer.
- **Versions** : versionName = `version` de `front/package.json` ; versionCode = numéro de run,
  strictement croissant, pour que chaque APK s'installe par-dessus le précédent.
- **Signature hors de Gradle**, par une clé de staging **stable** fournie par le secret
  `ANDROID_SIGNING_ENV_STAGING` (keystore PKCS12 en base64, mots de passe, alias). Gradle et npm
  tournent sans secret ; un job à part contrôle l'identité de l'APK, l'aligne et le signe. Sans ce
  secret, le canal est sauté avec une notice, jamais en échec.

## Conséquences

- Perdre la clé de staging oblige chaque testeur à désinstaller l'APK (et ses données locales)
  avant d'installer le suivant.
- L'APK n'est pas une mise à jour automatique : le testeur retélécharge la préversion. Une
  préversion remplacée ne se retrouve plus.
- `releases/latest` reste la release de production du bureau : `apk-staging` est toujours une
  prerelease.
- Une production mobile demandera sa propre clé de publication (jamais celle de staging), un
  canal `production` dans `scripts/mobile/apk.py` et `front/android/app/build.gradle`, et la
  décision du mode de distribution (store ou APK).
- iOS reste possible (même front, `npx cap add ios`), non livré.
