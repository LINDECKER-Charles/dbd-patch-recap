# Contrat de l'API

API HTTP en lecture seule, servie par `DbdPatchRecap.Api`. Ce document est le contrat entre le
back et le front : un champ ajouté ici s'ajoute des deux côtés, dans le même changement.

## Conventions

- Préfixe `/api`. Méthodes `GET` et `HEAD` seulement ; `OPTIONS` pour CORS. Toute autre méthode
  reçoit `405 method-not-allowed` avec `Allow: GET, HEAD`, de l'API elle-même : nginx relaie sans
  filtrer, sauf ce qu'il refuse avant de relayer, avec sa propre page d'erreur HTML, sans `code` ni
  `Allow` (comportement par défaut de nginx, non modifié) : `TRACE` reçoit `405`, une requête mal
  formée (encodage `%` invalide, `/api/patches/%ZZ`) reçoit `400`.
- JSON en `camelCase`. Les champs absents n'existent pas : une valeur inconnue vaut `null`, une
  liste vide vaut `[]`.
- Dates civiles au format `YYYY-MM-DD`, en UTC. Horodatages en ISO 8601 UTC (`2026-12-01T18:03:30Z`).
- Les identifiants d'énumérations sont des clés techniques en anglais, jamais des libellés :
  le front les traduit (lexique de la charte).
- Le texte des notes, les noms d'éléments et de patchs sont de la donnée, en anglais, jamais
  réécrits.
- Erreurs : `application/problem+json` (RFC 9457) avec les extensions `code` (stable, en
  `kebab-case`) et `traceId`. Codes : `invalid-interval`, `unknown-version`, `not-found`,
  `invalid-query`, `rate-limited`, `method-not-allowed`, `internal-error`. Toute réponse
  d'erreur, `429` compris, porte `type`, `title` et `status`.
- Cache : `ETag` **faible** (`W/"…"` : la compression change les octets, pas le contenu), dérivé
  de la version des données (identifiant de la dernière ingestion ayant modifié la base) ;
  `Cache-Control: public, no-cache`. Un `If-None-Match` valide renvoie `304`.
- Compression Brotli puis Gzip.

## Énumérations

```ts
type Role = 'killer' | 'survivor';
type Channel = 'live' | 'ptb';
type PatchType = 'chapter' | 'mid-chapter' | 'ptb' | 'hotfix' | 'bugfix' | 'backend';
type Nature =
  | 'addition' | 'buff' | 'nerf' | 'rework' | 'removal' | 'fix' | 'comfort' | 'unclassified';
type ElementKind =
  | 'killer' | 'power' | 'survivor' | 'perk' | 'addon' | 'item' | 'offering'
  | 'map' | 'realm' | 'chapter' | 'mode' | 'system';
type Category =
  | 'new-content' | 'killers' | 'survivors' | 'perks' | 'addons' | 'items' | 'offerings'
  | 'maps' | 'systems' | 'ui' | 'events' | 'other';
type BlockRole = 'change' | 'bugfix' | 'ptb-delta' | 'ptb-fix' | 'known-issue' | 'meta';
type LineStatus = 'delta' | 'context' | 'unknown';
type NoteKind = 'main' | 'hotfix' | 'ptb-to-live' | 'release-info';
```

Correspondance avec le lexique de la charte : `addition` Ajout, `buff` Buff, `nerf` Nerf,
`rework` Refonte, `removal` Retrait, `fix` Correctif, `comfort` Confort, `unclassified` Non classée ;
`chapter` Chapitre, `mid-chapter` Mi-chapitre.

Ordre d'affichage des catégories (fixe) : `new-content`, `killers`, `survivors`, `perks`,
`addons`, `items`, `offerings`, `maps`, `systems`, `ui`, `events`, `other`.

`buff` et `nerf` existent dans le contrat mais l'ingestion ne les attribue jamais d'elle-même
(voir [ADR 0004](adr/0004-nature-des-changements.md)) : ils ne viennent que d'une
classification validée.

## Types partagés

```ts
interface ImageRef {
  url: string;
  width: number | null;
  height: number | null;
  framed: boolean;          // règle Icône : à poser dans la forme de la famille ; toujours false hors ElementRef.icon
}

interface ElementRef {
  key: string;              // `${kind}:${slug}`, stable, indépendant du nom
  kind: ElementKind;
  slug: string;
  name: string;             // anglais, casse d'origine ("The Trapper", "Sprint Burst")
  nameFr: string | null;    // nom de la version française officielle, si connu
  role: Role | null;        // null : élément neutre (map, système…)
  owner: { key: string; kind: ElementKind; slug: string; name: string } | null;
  icon: ImageRef | null;    // règle Icône ; null si les visuels sont désactivés ou si rien ne le représente
}

interface PatchRef {
  id: string;               // "10.3.0" pour le live, "10.3.0-ptb" pour la PTB
  version: string;          // telle que publiée, normalisée en minuscules ("10.2.2b")
  channel: Channel;
  type: PatchType;          // 'ptb' pour toute PTB
  name: string | null;      // "Terrifier" ; null si la note n'en donne pas
  date: string;             // date de publication de la note principale (date live pour le live)
}

interface SourceRef {
  patchId: string;
  version: string;
  noteId: string;           // identifiant de la note source (gid Steam)
  sectionPath: string[];    // libellés d'origine, en anglais ("Content", "New Survivor Perks")
  url: string | null;       // note d'origine
  source: 'steam';
  publishedAt: string;      // horodatage de publication
  archivedAt: string;       // horodatage d'archivage du brut
  online: boolean;          // vrai si la note a une URL ; la disponibilité n'est pas vérifiée (MVP)
}

interface ChangeLine {
  text: string;             // texte d'origine, espaces normalisés, jamais réécrit
  depth: number;            // 0 = ligne de tête du bloc
  status: LineStatus;       // delta : marquée (was …)/(NEW) ; context : inchangée ; unknown : non déterminable
  previousValue: string | null;  // contenu de "(was …)", annotation seulement
  devNote: boolean;         // note de développeur rattachée au bloc
  heading: boolean;         // ligne-titre d'un groupe (nom d'élément en tête de bloc)
}

interface ChangeBlock {
  id: string;               // `${noteId}-${ordinal}` : stable pour une même note et une même version du parseur
  role: BlockRole;
  category: Category;       // catégorie de l'application
  topic: Category | null;   // pour un correctif : le thème de la section (Bug Fixes > Perks → 'perks')
  natures: Nature[];        // au moins une ; ['unclassified'] si inconnue
  elementPath: ElementRef[];// propriétaire puis sous-élément ([The Nurse, Anxious Gasp]) ; [] si aucun
  mentions: ElementRef[];   // éléments cités sans rattachement structurel (correctifs…)
  deferred: boolean;        // changement annoncé pour plus tard ("WILL BE IMPLEMENTED IN …")
  lines: ChangeLine[];      // ordre de la note, profondeur aplatie
  source: SourceRef;
}

interface Coverage {
  floorVersion: string;     // première version à partir de laquelle les notes live sont complètes
  floorDate: string;
  gaps: string[];           // versions live connues absentes après le plancher ("9.3.1")
}

interface Interval {
  from: string;             // inclus
  to: string;               // inclus
  fromVersion: string | null;
  toVersion: string | null;
  toIsLatest: boolean;      // la fin est la dernière version live
}
```

## Points d'accès

### `GET /api/meta`

```ts
interface Meta {
  apiVersion: string;
  latestLive: PatchRef | null;
  coverage: Coverage;
  lastIngestion: { at: string; status: 'ok' | 'failed' } | null;
  mediaEnabled: boolean;
}
```

### `GET /api/patches?includePtb=false`

Tous les patchs identifiés, du plus récent au plus ancien. Quelques centaines d'entrées : pas de
pagination. Une version publiée seulement avec une autre dans une note commune, sans note propre
(6.1.2 dans « 6.1.2/6.1.3 | BUGFIX PATCH »), n'a pas d'entrée : ses changements sont ceux de la
version principale, dont la note porte les deux numéros (parseur-steam.md §1.2).

```ts
interface PatchSummary extends PatchRef {
  complete: boolean;        // la note décrit le patch en entier (faux pour un résumé d'avant le plancher)
  changeCount: number;      // blocs de rôle 'change'
  bugfixCount: number;      // blocs de rôle 'bugfix'
  categories: { key: Category; count: number }[];   // blocs 'change', nombre décroissant
  newContent: { kind: ElementKind; count: number }[]; // éléments apparus dans ce patch (règle Nouveauté, première apparition sur son canal)
  chapterNumber: string | null;   // "47" ; null hors chapitre
  keyart: ImageRef | null;        // chapitre seulement, null si visuels désactivés
  relatedPtbId: string | null;    // live ⇄ PTB de même version
  relatedLiveId: string | null;
}
interface PatchList { patches: PatchSummary[] }
```

### `GET /api/patches/{id}`

```ts
interface SourceNoteRef {
  id: string; kind: NoteKind; title: string; url: string | null; source: 'steam';
  publishedAt: string; archivedAt: string; online: boolean;
}
interface PatchSection {
  path: string[];           // libellés d'origine
  role: BlockRole;
  category: Category;
  blocks: ChangeBlock[];
}
interface PatchDetail {
  patch: PatchSummary;
  notes: SourceNoteRef[];   // principale d'abord, puis hotfix, PTB-to-Live (contexte)
  previous: PatchRef | null;  // même canal
  next: PatchRef | null;
  sections: PatchSection[]; // ordre de la note, tous rôles ; le front replie bugfix, ptb-delta, known-issue, meta ; un bloc `meta` dans une section `change` est une note de section, hors comptes ;
                            // un bloc `change` dans une section `ptb-delta` est un changement live annoncé dans la zone PTB, absent de la PTB de même version (parseur-steam.md §5.6) : compté et repris par le récap
}
```

`404 not-found` pour un identifiant inconnu.

### `GET /api/patches/{id}/bugfixes`

Correctifs d'un patch, chargés quand l'utilisateur déplie le groupe du récap. Mêmes blocs, dans le
même ordre, que `BugfixSummary.keys` et `BugfixSummary.categories` ; filtres de catégorie, d'élément
et de rôle du front : règles « Clés d'un correctif », « Thème d'un correctif » et « Filtres du
front » du récap.

```ts
interface BugfixGroup {
  patch: PatchRef;
  topics: { key: Category; count: number }[];   // nombre décroissant
  blocks: ChangeBlock[];    // blocs de rôle 'bugfix', ordre de la note
}
```

`404 not-found` pour un identifiant inconnu ; un patch sans correctif renvoie `blocks: []`.

### `GET /api/recap`

Paramètres :

| Paramètre | Défaut | Règle |
|---|---|---|
| `from` | — | Date de début, incluse |
| `fromVersion` | — | À la place de `from` : la date de publication de cette version live, incluse |
| `to` | aujourd'hui (UTC) | Date de fin, incluse |
| `toVersion` | — | À la place de `to` : la date de cette version live, incluse |
| `includePtb` | `false` | Ajoute les notes PTB publiées dans l'intervalle |

Exactement un de `from` / `fromVersion` est requis (`400 invalid-interval` sinon, ou si
`from > to`). Une version inconnue donne `400 unknown-version`.

```ts
interface RecapStep {
  patch: PatchRef;
  natures: Nature[];        // union des blocs de l'étape
  blocks: ChangeBlock[];    // tous les blocs de ce patch pour cet élément
}
interface RecapItem {
  key: string;              // clé de l'élément, ou `block:${blockId}` pour un bloc sans élément
  element: ElementRef | null;
  category: Category;       // catégorie d'affichage de l'item (règle ci-dessous)
  categories: Category[];   // sa catégorie et celles de ses blocs, ordre fixe ; 'new-content' seulement si isNew
  role: Role | null;        // rôle de l'élément, sinon du titre de section le plus proche qui en porte un (Killer/Survivor,
                            // add-ons d'objets de survivant : Med-Kit, Toolbox, Map, Key, Fog Vial, Flashlight) ;
                            // null = neutre (vaut pour les deux rôles)
  natures: Nature[];        // union des étapes, ordre d'apparition
  isNew: boolean;           // category === 'new-content'
  steps: RecapStep[];       // de la plus ancienne à la plus récente
}
interface BugfixSummary {
  patch: PatchRef;
  count: number;            // blocs de rôle 'bugfix' du patch
  topics: { key: Category; count: number }[];   // nombre décroissant
  keys: string[][];         // un tableau par bloc 'bugfix', ordre de la note (keys.length === count) : clés de
                            // ses éléments (règle « Clés d'un correctif ») ; [] pour un bloc sans élément
  categories: Category[];   // thème de chaque bloc 'bugfix' (règle « Thème d'un correctif »), même ordre que keys
                            // (categories.length === keys.length === count) ; positionnel, doublons compris :
                            // `topics` en est le décompte
}
interface RecapFacet {
  element: ElementRef;      // complet, icône comprise ; les propriétaires y figurent : un personnage, ou un objet de
                            // survivant (item:fog-vial) pour ses add-ons ; owner.kind peut donc valoir item, et role
                            // retombe sur celui du propriétaire
  changes: number;          // blocs 'change' de l'intervalle que garde le filtre sur cette clé (règle Facettes)
  bugfixes: number;         // blocs 'bugfix' de l'intervalle dont les keys contiennent cette clé
}
interface Recap {
  interval: Interval;
  coverage: Coverage & { startsBeforeFloor: boolean };
  totals: { patches: number; changes: number; elements: number; perks: number; bugfixes: number };
  patches: PatchSummary[];  // patchs de l'intervalle, du plus ancien au plus récent
  newElements: ElementRef[];// éléments apparus dans l'intervalle (règle Nouveauté, live seulement), à toute position d'un chemin (personnages compris), ordre d'apparition
  facets: RecapFacet[];     // éléments filtrables de l'intervalle (règle Facettes ci-dessous)
  items: RecapItem[];       // rôle 'change' seulement ; tri : ordre des catégories, puis nom
  bugfixes: BugfixSummary[];// un résumé par patch qui a des correctifs, du plus ancien au plus récent ; blocs : GET /api/patches/{id}/bugfixes
  generatedAt: string;
}
```

Règles (exigences F1 et F2 du [cadrage](cadrage.md)) :

- **F1** : un patch est dans l'intervalle si son canal est `live` (ou `ptb` avec
  `includePtb=true`) et si sa `date` est dans `[from, to]`, bornes incluses. Aucun autre patch
  ne contribue.
- **F2** : un élément touché par plusieurs patchs donne **un** `RecapItem` et **une**
  `RecapStep` par patch, ordonnées. L'élément d'un bloc est le dernier de son `elementPath`
  (le plus précis) ; le propriétaire est porté par `ElementRef.owner`.
- Seuls les blocs de rôle `change` alimentent `items` ; ceux de rôle `bugfix` alimentent
  `bugfixes` (compte, thèmes, clés et thème de chaque bloc, sans les lignes : les blocs se chargent à
  la demande, correctifs repliés par défaut) ; les rôles `ptb-delta`, `ptb-fix`, `known-issue` et `meta` sont exclus du récap.
  Le rôle est celui du bloc, pas de sa section : un changement live rangé dans la zone PTB d'une
  note (absent de la PTB de même version, parseur-steam.md §5.6) a le rôle `change`.
- **Nouveauté** : un élément est nouveau si le premier patch live qui le rattache par son chemin
  est dans l'intervalle et qu'il y figure, à n'importe quelle position du chemin, dans un **bloc
  d'apparition** : bloc `change` de nature `addition` posée par la règle d'ingestion `section_new`,
  c'est-à-dire placé sous un titre « New … » (« New Killer », « New Survivor Perks »,
  parseur-steam.md §7.2). Un personnage dont tous les blocs finissent sur son pouvoir ou ses perks
  est donc nouveau ; un élément ancien dont le premier rattachement couvert est un ajustement, ou
  un ajout décidé sur le seul verbe de la ligne (« Added new chase music to The Ghost Face. » en
  5.7.2, « Added blood to Prestige hair. » sous « Visual Update: Haddie Kaur » en 6.6.0), ne l'est
  jamais. La même règle donne la première apparition PTB (`PatchSummary.newContent` d'une PTB,
  `introducedIn` avec `includePtb`). Limite assumée : une apparition d'avant le plancher annoncée
  hors titre « New … » n'est pas reconnue (The Trickster, « Added a new Killer » sous « FEATURES »
  de 4.6.0 PTB). Un item est `new-content` si son élément est nouveau, ou, sans
  élément, si son bloc est classé `new-content` à l'ingestion ; `isNew` vaut alors `true`. La
  règle ne regarde que le canal live, `includePtb` compris : un élément ajouté par une PTB de
  l'intervalle n'est ni dans `newElements` ni `isNew` tant que sa sortie live n'y est pas ; seul
  le `PatchSummary.newContent` de cette PTB le compte (première apparition sur le canal PTB), et
  l'état net le date de cette PTB (`introducedIn`, voir plus bas).
- **Catégorie d'un item** hors nouveauté : d'après le type de son élément (`killer`, `power` →
  `killers` ; `survivor` → `survivors` ; `perk` → `perks` ; `addon` → `addons` ; `item` →
  `items`, ou `killers` si son propriétaire est un tueur (jouets de The Terrifier) ; `offering` →
  `offerings` ; `map`, `realm` → `maps`), sinon la catégorie la plus
  fréquente de ses blocs hors `new-content` (à égalité, la plus récente ; `other` à défaut).
  `categories` réunit cette catégorie et celles des blocs, `new-content` n'y figurant que pour un
  item nouveau : `isNew` ⇔ `category === 'new-content'` ⇔ `'new-content' ∈ categories`. Les
  filtres par catégorie du front testent `categories` ; les blocs d'une étape gardent leur propre
  `category`.
- `totals.changes` compte les blocs `change`, `totals.elements` les items avec élément,
  `totals.perks` les facettes `perk` dont `changes` est non nul (le nombre de la rangée
  « Compétences » de la galerie de filtres), `totals.bugfixes` les blocs `bugfix`. Une perk
  seulement citée dans un bloc `change` sans élément compte donc pour `totals.perks`, comme pour sa
  facette et le filtre (règle Facettes) : en 10.0.0, « Auras Customization » (catégorie `ui`) cite
  en exemple Corrupt Intervention, Hex: Hive Mind et Hex: Pentimento. Restreindre ces mentions aux
  catégories d'élément perdrait de vrais changements (renommages de 9.0.0 et 9.4.0 en `other`,
  retouche de Reactive Healing en 7.1.1, désactivation de Breakdown et Wicked en 9.3.0).
- Le front dérive de `items` la vue état net, la vue chronologique, les filtres et leurs comptes.
- **Clés d'un correctif** : pour un bloc `bugfix`, les éléments de son `elementPath` puis de ses
  `mentions`, chacun suivi de la clé de son `owner` s'il en a un, sans doublon, dans l'ordre de
  première apparition. `BugfixSummary.keys[i]` est exactement ce calcul fait sur
  `GET /api/patches/{id}/bugfixes` → `blocks[i]` (même filtre, même ordre) : le front peut appliquer
  les mêmes règles au résumé replié et aux blocs chargés.
- **Thème d'un correctif** : `topic` du bloc (sa section, « Bug Fixes › Perks » → `perks`), à défaut
  sa `category`. `BugfixSummary.categories[i]` est le thème de `blocks[i]`, et `topics` compte ces
  thèmes par patch.
- **Icône** (`ElementRef.icon`, ADR 0011 et 0013) : la première image qui existe, dans cet ordre.
  1. L'image propre de l'élément (icône, à défaut portrait), `framed: false` : le site officiel la
     publie avec son cadre.
  2. Pour un `perk`, un `addon`, un `item` ou un `offering` : son icône du jeu
     (`tools/catalog/icons.seed.json`), `framed: true`. Elle se cherche par type et par nom de même
     forme lâche (accents, casse, espaces et famille de perk ignorés), sinon, hors perks, par
     graphie voisine (au plus 2 lettres d'écart sur 8 lettres ou plus, mêmes numéros). La recherche
     reste chez le tueur propriétaire s'il a des icônes, sinon parmi les icônes sans propriétaire ;
     un rôle connu des deux côtés doit concorder. Si plusieurs fichiers conviennent, cette étape ne
     donne rien.
  3. Pour un `addon` ou un `item` dont le propriétaire est un `killer` : l'icône du pouvoir de ce
     tueur, à défaut son portrait. D'un autre propriétaire : la seule image propre de celui-ci.
     Image prêtée, `framed: true`.
  4. Une `map` prend la première vue de son royaume, un `realm` la sienne (`framed: false`).

  Rien d'autre n'est emprunté (un chapitre ne prend pas son key art) : `null`, et le front montre
  le pictogramme de la famille. Toujours `null` quand les visuels sont désactivés.
- **Facettes** (galerie de filtres du front, portraits et icônes) : tout élément de type `killer`,
  `survivor`, `power`, `perk`, `addon`, `item`, `offering` ou `map` qui cible un bloc `change`,
  figure dans les mentions d'un bloc `change` sans élément (`elementPath` vide) ou figure dans les
  clés d'un bloc `bugfix` de l'intervalle, plus le propriétaire de chacun d'eux s'il est lui-même
  d'un de ces types (le royaume d'une map n'est pas une facette) ; au moins un des deux comptes
  est non nul. Ordre : type (dans l'ordre ci-dessus), puis nom sans article initial « The », casse
  et accents ignorés.
- **Filtres du front** sur une sélection de clés `S`, un rôle `R` et des catégories `C` ; chaque
  compte de facette est ce que garde le filtre sur sa seule clé.
  - Catégorie : un item est retenu si ses `categories` coupent `C` ; un bloc `bugfix`, si son thème
    est dans `C`.
  - Élément : un item avec élément est retenu si `element.key` ou `element.owner.key` est dans
    `S` ; un item sans élément (un seul bloc), si la clé d'une de ses `mentions` ou de leur
    `owner` est dans `S`. Un bloc `bugfix` est retenu si ses clés coupent `S`.
  - Rôle : le rôle d'une clé `k` est `facets[k].element.role` (rôle de l'élément, à défaut de son
    propriétaire) ; une clé hors facettes est neutre. Un bloc `bugfix` est retenu par `R` si
    aucune de ses clés n'a de rôle, ou si l'une a le rôle `R`.
  - Correctifs repliés : le front compte le bloc `i` d'un résumé s'il passe catégorie
    (`categories[i]`), sélection et rôle (`keys[i]`), exactement comme le bloc chargé
    `GET /api/patches/{id}/bugfixes` → `blocks[i]` (son thème, ses clés refaites par la règle
    « Clés d'un correctif », les facettes du récap) : résumé et blocs donnent les mêmes comptes,
    quelle que soit la combinaison de filtres.

### `GET /api/elements?kind=perk`

Liste des éléments connus d'un type (ou de tous sans `kind`), triés par nom.
`{ elements: ElementRef[] }`.

### `GET /api/elements/{kind}/{slug}`

```ts
interface ElementState { patch: PatchRef; lines: string[] }
interface HistoryEntry {
  patch: PatchRef;
  natures: Nature[];
  blocks: ChangeBlock[];    // blocs rattachés structurellement, tous rôles sauf ptb-delta/known-issue/meta
  mentions: ChangeBlock[];  // correctifs qui citent l'élément
}
interface ElementDetail {
  element: ElementRef;
  owner: ElementRef | null;
  children: { kind: ElementKind; elements: ElementRef[] }[];   // pouvoir, compétences, add-ons…
  aliases: { name: string; until: PatchRef | null }[];         // anciens noms
  firstSeen: PatchRef | null;     // premier patch live qui rattache l'élément par son chemin, à défaut premier patch PTB ; les mentions
                                  // et les blocs ptb-delta, known-issue et meta ne comptent pas (comme pour history)
  releaseDate: string | null;     // référentiel, indicatif
  officialSummary: { en: string | null; fr: string | null };  // résumé du site officiel, sans valeurs chiffrées
  currentState: ElementState | null;  // dernier texte complet connu sur le canal live, s'il n'est pas périmé
  currentStateGap: 'undocumented' | 'outdated' | null;  // raison d'un currentState nul ; null s'il est présent
  documentedSince: string;        // version plancher
  media: { portrait: ImageRef | null; render: ImageRef | null; background: ImageRef | null; views: ImageRef[] };
  history: HistoryEntry[];        // du plus récent au plus ancien
}
```

Un ancien slug (élément renommé) répond `301` vers le slug courant.

### `GET /api/elements/{kind}/{slug}/net?from=…&to=…`

Mêmes paramètres d'intervalle que `/api/recap`, `includePtb` compris : il ajoute aux `steps` les
étapes PTB de l'intervalle, comme dans le récap, et peut dater l'apparition d'une PTB
(`introducedIn`) ; `before` et `after` restent des textes live.

```ts
interface DiffSegment { text: string; op: 'equal' | 'delete' | 'insert' }
interface NetState {
  element: ElementRef;
  interval: Interval;
  before: { patch: PatchRef; segments: DiffSegment[] } | null;
  after: { patch: PatchRef; segments: DiffSegment[] } | null;
  beforeGap: 'introduced' | 'undocumented' | 'outdated' | null;  // raison d'un before nul ; null s'il est présent
  afterGap: 'undocumented' | 'outdated' | null;                  // raison d'un after nul ; null s'il est présent
  introducedIn: PatchRef | null;  // l'élément est apparu dans l'intervalle (règle ci-dessous) : rien n'existait avant
  documentedSince: string;
  steps: RecapStep[];             // étapes de l'intervalle, du plus ancien au plus récent
}
```

- `before` : état juste avant la période, soit le dernier texte complet live publié **avant**
  `from` ; ses segments portent `equal` et `delete`. `after` : état à la fin de la période, même
  règle que `ElementDetail.currentState` bornée à `to` : dernier texte complet live publié
  **jusqu'à `to` inclus**, dans l'intervalle ou avant lui ; segments `equal` et `insert`. Sans
  texte dans l'intervalle ni changement qui le dépasse, `after` est donc le même texte que
  `before` (segments tous `equal`). Diff mot à mot calculé par le serveur.
- `introducedIn` : patch live où l'élément apparaît (règle Nouveauté du récap) s'il est dans
  l'intervalle. Avec `includePtb=true`, un élément dont la première apparition PTB
  (`PatchSummary.newContent` de la PTB) est dans l'intervalle, sans texte live avant `from` ni
  rattachement live antérieur à cette PTB, reçoit `introducedIn` = cette PTB, prioritaire sur sa
  sortie live puisqu'elle ouvre les étapes ; `beforeGap` vaut alors `introduced`.
- Sans texte complet de part ou d'autre, le côté manquant vaut `null` et l'autre est renvoyé
  sans marquage (`equal` seulement). Rien n'est déduit des annotations `(was …)`.
- **Texte périmé** (`outdated`) : un texte complet ne vaut que tant qu'aucun bloc `change` live,
  non différé, dont l'élément **cible** (dernier du `elementPath`) est cet élément, n'est publié
  dans un patch postérieur à celui du texte, le bloc qui porte le texte excepté. `before` est
  périmé si un tel bloc existe entre son patch et `from` (exclu) ; `after` si un tel bloc publié
  jusqu'à `to` inclus suit son patch (`afterGap: 'outdated'`). Même règle pour
  `ElementDetail.currentState` (tout patch live postérieur) : quand `interval.toIsLatest` est vrai
  (aucun patch live après `to`), `after` et `afterGap` valent `currentState` et `currentStateGap`. `undocumented` : aucun texte complet
  live publié de ce côté (avant `from`, jusqu'à `to`, ou jamais). Un changement d'add-on ne périme
  donc pas le texte de son tueur.
- **Raisons d'absence**, libellés du front : `introduced` « Absent avant {introducedIn.version} »
  (EN « Not in the game before {version} ») ; `undocumented` selon le côté : `beforeGap`
  « Aucun texte complet publié avant la période » (EN « No full text published before this
  period »), `afterGap` « Aucun texte complet publié jusqu’à la fin de la période » (EN « No full
  text published by the end of this period »), `currentStateGap` « Aucun texte complet publié » (EN
  « No full text published ») ; le plancher `documentedSince` n'entre dans aucun de ces libellés,
  l'élément pouvant être apparu après lui : il reste servi pour une mention discrète « Notes
  archivées depuis la {documentedSince} » ; `outdated` « Dernier texte complet dépassé par des
  changements partiels » (EN « Last full text superseded by partial changes »).

### `GET /api/search?q=…&limit=20`

```ts
interface SearchResult {
  query: string;
  elements: {
    element: ElementRef;
    match: 'name' | 'alias' | 'french-name' | 'owner';
    matchedAlias: string | null;    // ancien nom, ou nom français, qui a trouvé l'élément
    changeCount: number;
  }[];
  changes: {
    block: ChangeBlock;
    element: ElementRef | null;
    snippet: string;                // texte brut, jamais de HTML
    highlights: [number, number][]; // [début, longueur] dans snippet
  }[];
  patches: PatchRef[];              // correspondance sur la version ou le nom
}
```

Classement des éléments : nom, ancien nom ou nom français exact, puis préfixe, puis similarité
trigramme (`pg_trgm`), accents et casse ignorés. **F7** : un nom de compétence, actuel, ancien ou
français, met sa fiche en tête. Le nom français officiel (`ElementRef.nameFr`, quand il diffère du
nom anglais) est cherchable dans les deux langues d'interface (`match: 'french-name'`) ; ce n'est
ni un ancien nom (absent de `ElementDetail.aliases`) ni un ancien slug. `q` est rogné (blancs de tête et de fin retirés) avant toute règle : rogné, il compte
de 2 à 100 caractères Unicode (points de code : un emoji compte pour un), sans caractère de
contrôle hors blancs (`400 invalid-query` sinon ; un `q` fait de blancs seulement est donc refusé).
`query` renvoie la forme rognée.

## Visuels

Quand `Media__Enabled=true` (partout, [ADR 0016](adr/0016-visuels-servis.md)), les `ImageRef.url`
valent `/media/<chemin relatif au fonds dbd-assets/assets>`, chemins tirés du référentiel. L'API
ne sert aucun fichier : le conteneur `web` (nginx) sert `/media/<chemin>` depuis la copie WebP
dérivée `<chemin>.webp` que porte son image (`media/` du dépôt, Git LFS). Faux, toutes les images
valent `null`. Le front préfixe les URL par `apiUrl` (indispensable sous Capacitor) et reste
complet sans aucune image.

## Santé

`GET /health/live` (processus) et `GET /health/ready` (base joignable), hors `/api`.
