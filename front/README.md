# DBD Patch Recap — front

Angular 22 standalone (OnPush, signals, zone.js) + Ionic 9 en mode `md` + Capacitor 8 + Tauri 2
(application de bureau, `desktop/`). Ionic ne fournit que la coque (`ion-app`, `ion-tabs`,
`ion-header`, `ion-content`, `ion-modal`) ; le contenu est en balisage natif avec les classes
`pr-*` de la charte (`design/charte/`).

Contrat d'API : `docs/api.md`. Architecture et ports : `docs/architecture.md`.

## Commandes

Node 22 (`.nvmrc`), npm.

| Commande                | Effet                                                                                              |
| ----------------------- | -------------------------------------------------------------------------------------------------- |
| `npm ci`                | installe les dépendances (lockfile)                                                                |
| `npm start`             | serveur de dev sur http://localhost:4200, `/api` → :8210 et `/media` → :4310 (`proxy.conf.json`)   |
| `npm run build`         | build de production dans `dist/front/browser`                                                      |
| `npm test`              | tests du générateur de thème (`node --test`) puis tests unitaires (Vitest + jsdom)                 |
| `npm run test:watch`    | tests unitaires en continu                                                                         |
| `npm run lint`          | ESLint (angular-eslint), Prettier en contrôle, thème à jour par rapport à la charte                |
| `npm run format`        | Prettier en écriture                                                                               |
| `npm run tokens`        | régénère `src/theme/tokens.css` et `src/theme/composants.css` depuis la charte                     |
| `npm run cap:sync`      | build `mobile` puis synchronisation du projet Android (`android/`, versionné)                      |
| `npm run desktop:dev`   | application de bureau (Tauri) sur le serveur de dev ; Rust 1.100.1 (`desktop/rust-toolchain.toml`) |
| `npm run desktop:build` | installeur Windows (NSIS) de la variante de développement, branchée sur la pile locale             |

## Thème

- `src/theme/tokens.css` est généré depuis `design/charte/tokens.json` et `src/theme/composants.css`
  est une copie filtrée de `design/charte/bundle.css` (règles d'aperçu retirées), par
  `tools/design/generate-tokens.mjs`, lancé avant `start` et `build`. Les deux fichiers sont
  versionnés : l'image Docker ne copie que `front/` et doit construire sans la charte (le générateur
  ne fait rien si la charte est absente et les sorties présentes). Ne jamais les éditer à la main ;
  `npm run lint` échoue s'ils ne correspondent plus à la charte.
- `src/theme/variables.scss` : correspondance Ionic (variables `--ion-*` reliées aux jetons).
- `src/theme/app.scss` : classes `app-*` (mise en page, états, compléments de la charte). Aucune
  nouvelle classe `pr-*` hors de la charte.
- Polices : Roboto et Roboto Condensed (Fontsource, 400/700). Aucune image de Behaviour n'est
  embarquée : les visuels viennent de l'API (`/media`), avec repli sur des emplacements vides.

## Structure

```
src/
  app/
    app.ts, app.config.ts, app.routes.ts   coque, providers, routes
    shell/tabs.page.ts                     onglets Récap / Chronologie / Recherche
    core/                                  services sans UI
      api/          contract.ts (miroir de docs/api.md), ApiClient, ApiError, routes
      config/       /config.json chargé au démarrage (APP_CONFIG)
      analytics/    Umami, navigateur seulement, si l'identifiant est renseigné
      data/         services par ressource, réseau d'abord puis cache (NetworkFirst) ;
                    LoadState, l'état de chargement commun aux écrans (load-state.ts)
      storage/      cache hors ligne IndexedDB (LRU par famille), localStorage protégé
      network/      état du réseau (navigateur + verdict de l'API)
      preferences/  dernière partie, langue, rôle, PTB
      i18n/         service de langue, dictionnaires typés, textes communs
      format/       dates, nombres, pluriels FR/EN
      labels/       libellés des énumérations de l'API, classes de la charte
      media/        URL des images de l'API
      layout/       largeur d'écran (Viewport) pour ce que le CSS seul ne décide pas
      navigation/   AppLinks (liens dans l'onglet courant), titres de document
      platform/     coquille empaquetée (Capacitor ou Tauri) : ni /config.json ni Umami
    shared/
      layout/barre/ barre de page (ion-header)
      ui/           composants de la charte + états (squelette, vide, erreur, hors ligne),
                    feuille du bas (feuille/), lignes d'un bloc de note (lignes-note/)
    features/<écran>/
      <écran>.page.ts    page routée
      <écran>.i18n.ts    dictionnaire FR/EN de l'écran
  testing/          socle de tests (providers, rendu, jeux de données)
  theme/            tokens.css, composants.css (générés), variables.scss, app.scss
public/config.json  configuration de dev, remplacée au déploiement
desktop/           coquille Tauri 2 (Rust) : fenêtre, liens externes au navigateur, mises à jour
android/           projet natif Capacitor : canal (`-PrecapChannel`), versions, icônes de lanceur
```

## Ajouter ou construire un écran

Chaque écran vit dans son dossier `features/<écran>/` et ne touche pas aux fichiers partagés :

1. **Textes** : tout texte d'interface va dans `features/<écran>/<écran>.i18n.ts`, déclaré par
   `defineMessages('<écran>', { fr: {...}, en: {...} })`. L'anglais doit avoir les mêmes clés que le
   français (contrôlé par le typage et par `core/i18n/i18n.spec.ts`, où ajouter le nouveau
   dictionnaire ; ce test vérifie aussi l'espace insécable avant « : ; ? ! » de chaque texte
   français, fonctions rendues sur des arguments d'essai). Pluriels et paramètres : fonctions (`(n: number) => plural(n, 'fr', ...)`). Dans
   le composant : `protected readonly m = injectMessages(ECRAN_I18N);` puis `{{ m().cle }}`.
2. **Données** : passer par les services de `core/data` (`RecapService`, `PatchesService`,
   `ElementsService`, `SearchService`, `MetaService`). Ils rendent un `Loaded<T>`. L'écran le
   branche sur un `LoadState<T>` (`core/data/load-state.ts`) : `resourceLoadState(rxResource(…))`
   en général (`reload()` pour « Réessayer »), `toLoadState` quand un repli hors ligne s'ajoute
   (récap). `<app-bandeau-hors-ligne [loaded] [subject]>` déduit seul le bandeau : « Hors ligne »
   si l'API est injoignable, « Données enregistrées le … » après une erreur serveur, rien pour une
   donnée réseau. Une `ApiError` remontée se lit par son `code` (`not-found`,
   `invalid-interval`…), jamais par son message.
3. **Gabarit** : `<app-barre>` puis `<ion-content>` ; un seul `h1` par écran, dans tous les états :
   tant que le titre du contenu n'existe pas (chargement, vide, erreur), `[heading]` met le titre
   de barre en `h1`. États avec `app-squelette`, `app-etat-vide`, `app-etat-erreur`,
   `app-bandeau-hors-ligne`. Lignes d'un bloc de note : toujours `app-lignes-note` (contexte grisé,
   notes de développeur étiquetées, légende « annoncé pour plus tard ») ; feuille du bas :
   `app-feuille`, et `app-feuille-source` pour une note qui n'est plus en ligne.
4. **Liens** : `AppLinks` (`patch`, `element`, `netState`, `settings`) garde les pages de détail
   dans l'onglet courant. Les routes elles-mêmes sont dans `app.routes.ts` (déjà déclarées pour les
   sept écrans) ; une nouvelle route se déclare là, avec une clé de titre de
   `core/navigation/page-title-strategy.ts`.
5. **Paramètres de route** : liés aux `input()` de la page (`withComponentInputBinding`), jamais
   `input.required` : `ion-router-outlet` les pose juste après la création de la page. Le retour par
   défaut d'une page de détail est `AppLinks.currentTabUrl()`.
6. **Composants** : standalone, `ChangeDetectionStrategy.OnPush`, `input()`/`output()`/`model()`,
   sélecteur préfixé `app-`, identifiants en anglais. Les composants de la charte gardent leur hôte
   en `display: contents` (`host: { class: 'app-contents' }`).
7. **Tests** : à côté du fichier (`*.spec.ts`), avec `render()` et les jeux de données de
   `src/testing/`.

## Configuration d'exécution

`/config.json`, lu au démarrage (sans cache, délai de 5 s, repli sur `environment.ts`) :

```json
{
  "apiUrl": "",
  "siteUrl": "http://localhost:4200",
  "environment": "development",
  "umamiWebsiteId": ""
}
```

`apiUrl` vide = même origine (proxy en dev, nginx en production). Une app empaquetée ne lit pas ce
fichier : Capacitor utilise `environment.mobile.ts` (configuration `mobile`), Tauri
`environment.desktop.ts` (configuration `desktop`), que la CI réécrit avec l'origine publique du
canal livré (EXPLOITATION.md, [bureau](../docs/devops/EXPLOITATION.md#application-de-bureau) et
[Android](../docs/devops/EXPLOITATION.md#application-android-de-test)).

Umami (navigateur, production) reçoit les URL sans requête ni fragment (`data-exclude-search`,
`data-exclude-hash`) : la date de dernière partie (`debut`) et la recherche (`q`) restent sur
l'appareil.

## Données et cache hors ligne

- `core/storage/offline-cache.ts` : une file LRU par famille (`CACHE_CAPACITY`). `SCHEMA` est la
  version de la forme des données enregistrées : la relever à tout changement incompatible du
  contrat (et ajouter l'ancienne à `LEGACY_SCHEMAS`, purgée au premier accès), sinon un récap
  enregistré par l'ancienne version serait servi au nouveau code.
- Récap : seul le dernier est gardé. Sans réseau, l'écran sert le dernier récap enregistré, quelle
  que soit sa période ; liens et formulaire suivent alors la période de la donnée affichée.
- Correctifs du récap : le récap n'en porte que des résumés par patch (`BugfixSummary`). Chaque
  patch est un groupe replié ; sa première ouverture charge `GET /api/patches/{id}/bugfixes`
  (réseau d'abord, famille `bugfixes`). Chaque bloc se juge sur ses clés et son thème
  (`BugfixSummary.keys[i]` et `categories[i]`, refaits sur un bloc chargé par `bugfixKeys` et
  `bugfixTopic`, règles « Clés d'un correctif » et « Thème d'un correctif ») : un bloc compte s'il
  porte une clé choisie (toute clé sans sélection), passe le rôle (aucune clé n'a de rôle, ou l'une
  a ce rôle ; rôle d'une clé : celui de sa facette, `keyRoles`) et passe la catégorie (son thème est
  choisi, ou aucune catégorie ne l'est). Un seul prédicat (`keepsBugfix`) sert au groupe replié et
  au groupe ouvert : ils donnent le même compte pour toute combinaison de filtres (test de parité
  dans `recap-view.spec.ts`) ; un groupe sans bloc retenu est masqué.
- Filtres d'élément (règle « Filtres du front » de `docs/api.md`) : un item avec élément est retenu
  par son élément ou son propriétaire ; un item sans élément, par ses mentions ou leurs
  propriétaires. Chaque compte de facette est ce que garde le filtre sur sa seule clé.
- Puces de nature et de catégorie : seulement celles présentes sur la période (`presentNatures`,
  `presentCategories` ; Correctif dès qu'il y a des correctifs), plus celles déjà dans l'URL pour
  qu'un filtre actif reste retirable. Buff et Nerf n'apparaissent qu'une fois classés (ADR 0004).
- Galerie de filtres du récap (`shared/ui/galerie-filtres`, styles `pr-galerie*` de la charte,
  rangées dérivées de `Recap.facets` par `features/recap/recap-facets.ts`) : directement sur la
  page, sous le sélecteur de rôle, sans feuille, liste déroulante ni rangée repliée (demande de
  l'utilisateur). Dans chaque rangée, les éléments changés d'abord (ordre de l'API : nom sans
  « The »), puis ceux qui n'ont que des correctifs, en retrait, après un repère ; l'en-tête de
  rangée dit les deux comptes (« Compétences 88 + 36 avec correctifs seuls », le premier égal à
  « 88 compétences touchées » de l'en-tête). Sélection multiple (union), dans l'URL
  `elements=killer:the-trapper,perk:sprint-burst` avec le rôle de la vue (`role=`) ; l'ancien
  `element=` est encore lu, jamais écrit. Le rôle actif restreint les rangées (neutres gardés) ;
  sous un rôle, chaque tuile compte ce que la vue garde sur sa seule clé avec ce rôle
  (`filterRecap`, pastille, nom accessible et en-tête de rangée compris) et une tuile que le rôle
  vide disparaît ; passer à un rôle retire les éléments choisis de l'autre. Sans `role=` dans l'URL, un élément
  choisi de l'autre rôle que la préférence fait voir les deux rôles, sans écrire la préférence
  (`viewRole`). « Tout effacer » revient aux deux rôles dans l'URL (`role=tous`), sans toucher la
  préférence, comme pour les PTB. Une clé inconnue de la période (lien de fiche, autre période)
  reste choisie ; sa puce prend le nom lu sur la fiche de l'élément (`ElementsService.detail`,
  réseau puis cache), à défaut son slug mis en forme, jamais la clé brute. Sous les rangées, une
  zone de sélection de la hauteur d'une cible tactile, présente dès le premier rendu et collée au
  bas de l'écran tant que la galerie défile : « Choisissez un portrait ou une icône pour filtrer »,
  puis, après un choix, les puces (une ligne qui défile jusqu'à la dernière ajoutée) et « Voir les
  N changements » (à défaut « Voir les N correctifs ») : le titre de la première section défile en
  haut et prend le focus. Un choix n'insère ni ne décale rien au-dessus des tuiles, et un toucher
  ne fait défiler ni la page ni la rangée (seul le focus clavier ramène une tuile en vue) : la
  tuile voisine reste sous le doigt. Le titre « Filtrer par » est lu, pas affiché. Tuiles
  compactes à toutes les largeurs (64 × 62 px, visuel 40 px, nom sur une ligne avec ellipse, nom
  complet dans l'infobulle et le nom accessible). Moins de 1024 px : une ligne qui défile par
  rangée (écart assumé à la règle « pas de défilement horizontal », limité à la rangée, comme les
  puces de nature) ; bureau : `GALLERY_COLUMNS` (10) colonnes, deux lignes rendues, « Tout
  afficher (N) » déplie sur place (les entrées repliées ne sont pas rendues, donc jamais
  focalisables cachées). Clavier : un seul arrêt Tab par rangée
  (la dernière focalisée, sinon l'entrée choisie, sinon la première), flèches, Début et Fin dans
  la rangée (haut et bas d'une ligne sur bureau), `aria-pressed` gardé. La fiche d'un élément
  filtrable mène au récap filtré
  (`AppLinks.recapOf`, rôle de l'élément imposé) dès qu'une date de dernière partie est retenue
  et que l'élément a de quoi y figurer : un changement, un correctif ou une mention live depuis
  cette date dans son historique (`hasActivitySince`), sinon la fiche dit « Aucun changement
  depuis votre dernière partie » sans lien. Un élément qui a des enfants (personnage, tueur) garde
  le lien : son historique ne porte pas les changements de ses compétences ou add-ons.
- Comptes du récap : la barre de filtres et les en-têtes de catégorie comptent les blocs de
  changement, comme l'en-tête ; les correctifs ont leur propre compte dans leur section.
- État net : `ptb=1` (lien venu d'un récap avec PTB) ajoute les étapes PTB ; un côté sans texte
  dit pourquoi (`introduced`, `undocumented`, `outdated`). `undocumented` ne cite jamais le plancher
  des notes : « Aucun texte complet publié avant la période » (avant), « … jusqu'à la fin de la
  période » (après), « Aucun texte complet publié » (fiche, ou les deux côtés). Les étapes par patch
  se disent « N modifications » (carte et état net) ; « changement » désigne toujours un bloc.
- Fiche patch : un bloc `meta` logé dans une section de changements est une note de section (texte
  seul, sans badge de nature), hors des comptes (filtre sur `block.role`).
- Navigation : tous les chunks de route sont préchargés (`PreloadAllModules`) pour que le web
  hors ligne ouvre un onglet jamais visité ; si un chunk manque quand même, un toast dit « Hors
  ligne » au lieu d'ignorer le geste (`notifyNavigationFailure`).
- Récap vide : période ouverte « Aucun patch publié depuis. » ; période close (`toIsLatest` faux)
  « Aucun patch publié sur la période. » et aide « Élargissez la période. ».
- Dates du jour : toujours `todayUtc(CLOCK())`, le jour UTC de l'API (fin par défaut d'un
  intervalle). Un jour local en avance sur l'UTC donnerait un récap `from > to`.
- Plancher « Depuis le début » : celui du récap chargé, à défaut celui de `MetaService` (réseau
  puis cache), lu à l'accueil et à chaque ouverture du formulaire de période.
- Recherche : un compte qui atteint le plafond (`limit`, 20 puis 50) s'affiche « 20+ » ; « Afficher
  plus » relève le plafond une fois la liste entière montrée. Un élément trouvé par son nom français
  (`match: 'french-name'`) montre ce nom, surligné, sous le nom anglais, dans les deux langues.
- Noms d'éléments (ADR 0010) : toujours le nom anglais, balisé `lang="en"` ; en interface française,
  le nom français officiel en complément (`Labels.frenchName`, classe `app-nom-fr`) sous le titre
  d'une fiche, d'une carte et d'un état net, dans les nouveautés du récap, les enfants d'une fiche et
  les résultats de recherche ; dans l'infobulle seulement sur les tuiles compactes de la galerie.
