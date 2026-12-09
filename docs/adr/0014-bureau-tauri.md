# 0014 — Application de bureau Tauri, distribuée par les releases du dépôt

## Contexte

La cible bureau (Q8) était ouverte entre Tauri et une PWA, et [0008](0008-client.md) avait
reporté Tauri. Le dépôt sera public : là où Bloodborne Legendary Run publie depuis un dépôt privé
vers un dépôt public séparé, les installeurs peuvent vivre ici, à côté du code qui les produit. La
chaîne dev → test → main existe déjà pour les images ([0009](0009-hebergement.md)).

## Décision

- **Une coquille Tauri 2** (`front/desktop`) autour du même front Angular, construit dans la
  configuration `desktop` : aucun écran propre au bureau. La page n'a aucune permission IPC ; un
  lien HTTPS externe s'ouvre dans le navigateur du poste, toute autre navigation hors du front
  embarqué est ignorée.
- **Configuration au build**, comme sous Capacitor : l'API et `/media` sont joints par l'origine
  publique du site (`PUBLIC_SITE_URL`), qui les relaie. La WebView a pour origine
  `https://tauri.localhost` (`useHttpsScheme`), ajoutée à `CORS_ORIGINS`. Aucune mesure
  d'audience.
- **Windows seul** : installeur NSIS par utilisateur (sans droits d'administration), WebView2 du
  système.
- **Trois variantes**, aux identifiants distincts et installables côte à côte : développement
  (seule construite sur un poste), staging et production (construites par la CI seule).
- **Distribution par les releases GitHub du dépôt.** Staging : prerelease `desktop-staging`,
  recréée après chaque déploiement staging. Production : release `vX.Y.Z`, immuable, du commit
  promu, après le déploiement de production. Version : celle de `front/package.json`, suivie du
  numéro de run (`0.4.2+183`).
- **Mises à jour** par le greffon updater de Tauri : manifeste `latest.json` de la release du
  canal, signature minisign par une clé propre au canal, version liée à la signature
  (`requireSignedVersion`). Proposées au démarrage dans un dialogue natif, jamais imposées.
- **Une nouvelle application de bureau en production = une version relevée** dans
  `front/package.json`. Sans cela, la production web est livrée et la release existante reste.

## Conséquences

- Pas de signature Authenticode : SmartScreen avertit au premier lancement. À reconsidérer
  (certificat de signature de code) avant une diffusion large.
- La clé privée de mise à jour d'un canal vit dans le coffre : perdue, les installations
  existantes ne peuvent plus être mises à jour.
- Une mise à jour publiée ne se retire pas : on la remplace par une version supérieure.
- `releases/latest` désigne le manifeste de production : toute autre release publiée sur ce dépôt
  doit être une prerelease.
- macOS et Linux restent possibles (mêmes sources, autres runners), non livrés.
