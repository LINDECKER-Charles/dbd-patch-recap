# Spec — parseur des notes de patch Steam (Dead by Daylight)

Corpus analysé : `scratchpad/steam/all.json`, réponse brute de
`ISteamNews/GetNewsForApp/v2/?appid=381210&count=1000&feeds=steam_community_announcements&maxlength=0`,
952 items du 2016-02-04 au 2026-12-01. Prototype : `scratchpad/scripts/proto_parser.py`
(`classify`, `tree`, `measure`, `sample`). Sorties de mesure : `scratchpad/out/` (`measure.txt`,
`coverage.tsv`, `headings.tsv`, `classify.txt`, `gazetteer.json`). Fixtures : `specs/fixtures/`.

Tous les chiffres ci-dessous sont mesurés sur ce corpus, sauf mention « estimé ».

---

## 0. Conclusions qui pèsent sur le schéma, l'API et le front

1. **Plancher de couverture : `6.0.1` (2022-06-16).** À partir de là, toutes les versions live
   ont une note Steam complète, sauf `9.3.1` (aucune annonce, aucune mention). Le premier
   chapitre/mid-chapter complet de la série continue est `6.1.0` (2022-07-19). Avant, la couverture
   est trouée : les annonces renvoient au forum (fermé) ou manquent.
2. **Une note live ≠ un delta contre le live précédent, en entier.** Depuis 2021, les notes live
   de chapitre et de mid-chapter contiennent une section *delta contre la PTB* (« Changes from PTB »,
   « Public Test Build (PTB) Adjustments », « Fixes from PTB »). C'est le cas de 34 notes live, soit
   1 219 lignes. Ces lignes ne sont **pas** des changements pour un joueur live : leurs `(was X)`
   donnent la valeur PTB. Elles sont pourtant la seule source de certaines valeurs finales d'un
   contenu nouveau : 35 % des valeurs chiffrées de ces sections sont absentes du corps de la note.
   Elles sont donc stockées, mais hors chaîne de récap.
3. **Les annonces « PTB-to-Live » sont redondantes avec la note live qui les suit** : 14 annonces,
   dont 11 n'ont pas de version dans le titre, et 14 sur 14 précèdent la note live `X.Y.0` de 1 à
   12 jours. Elles sont exclues du récap, rattachées au patch par la date et affichées comme contexte.
   Niveau de preuve : la redondance n'est vérifiée que sur deux valeurs recoupées (Terrifier 10.3.0,
   Xenomorph 8.6.0). La décision d'exclusion tient quand même, car la note live est la publication
   de référence ; la redondance reste à confirmer sur un échantillon plus large.
4. **L'unité de changement n'est pas la ligne, c'est le bloc d'élément.** Depuis 2024, les mises à
   jour de perks redonnent la description complète. Seules les lignes marquées `(was …)` ou
   `(NEW)` ont changé. En 2026, 35 blocs de perk sur 62 mélangent lignes marquées et lignes de
   contexte. Le schéma doit distinguer `delta` / `contexte` / `inconnu` par ligne.
5. **La nature buff/nerf ne se déduit pas fiablement du texte** : 83 % de précision sur 30
   lignes vérifiées, et seulement 4,7 % des lignes sont éligibles. La règle retenue est la nature
   « non classée » par défaut. Hors correctifs, 77 % des lignes restent non classées depuis le
   plancher.
6. **Le rattachement à un élément exige le référentiel externe** (tricky.lol et site officiel).
   La structure seule (héritage groupe/titre) rattache 66,7 % des lignes hors correctifs depuis le
   plancher. Le gazetteer amorcé sur le corpus ne compte que 82 noms et n'apporte que 27 lignes.

---

## 1. Classification des titres

### 1.1 Dédoublonnage des items

- 952 items, 952 `gid` distincts, mais seulement **741 couples `(titre, contents)` distincts**.
  Il y a 210 groupes de doublons à titre et date identiques (2016 : 88, 2017 : 94, 2018 : 28).
  Dans chaque groupe, une copie porte les tags `auto_migrated, hide_library_overview,
  hide_library_detail` : c'est la migration du flux par Steam.
- **Règle** : clé de contenu = `(trim(title), sha256(contents))`. Dans un groupe, on garde l'item
  **sans** tag `auto_migrated`, puis le plus ancien `date`, puis le plus petit `gid`. Les autres
  `gid` restent dans `source_note_alias` pour la traçabilité.
- Un même titre peut revenir à une autre date avec un autre contenu (« Developer Update | May 2024 »
  ×2, « Twitch #25 » ×2). Ce ne sont pas des doublons : la clé de contenu suffit.
- Le tag `patchnotes` n'est pas fiable : 91 items seulement, absent de la plupart des notes de
  chapitre. Ne pas s'en servir.

### 1.2 Extraction de la version

```
VERSION_RE = (?<![\d.])(\d{1,2})\.(\d{1,2})\.(\d{1,2})([a-zA-Z])?(?!\d)
normalisée : f"{maj}.{min}.{patch}{suffixe.lower()}"   # "7.7.0A" -> 7.7.0a ; "7.3.3." -> 7.3.3
ordre      : (maj, min, patch, suffixe)                 # 10.2.2 < 10.2.2a < 10.2.2b < 10.3.0
```
- Plusieurs versions dans un titre : `6.1.2/6.1.3 | BUGFIX PATCH`, `Updates 1.2.0 & 1.2.1`. La version
  principale est la plus haute ; sections, blocs et états vont à son patch. Une version secondaire qui
  a sa propre note (1.2.0) garde son patch, et la note multiversion s'y rattache en `hotfix`. Une
  version que les titres ne citent **qu'en second** (6.1.2) n'a pas de patch propre : elle est fusionnée
  dans la version principale. Selon la note 6.1.2/6.1.3, certaines plateformes reçoivent 6.1.2,
  d'autres 6.1.3, « largely the same » (6.1.3 ajoute un correctif du Bloodweb) : la note ne sépare pas
  leurs changements. Un patch 6.1.2 sans bloc, marqué complet, affichait « 0 changement » ; marqué
  incomplet, il plaçait dans la chronologie le repère « Notes incomplètes » réservé aux résumés d'avant
  le plancher. Effet sur l'archive : 220 → 219 patchs, aucun bloc déplacé.
- `2.0.1a` désigne une mise à jour de la PTB 2.1.0 (2018). C'est un artefact de numérotation, avant
  le plancher.

### 1.3 Règles de classe (ordre d'évaluation)

| # | Classe | Règle (regex insensible à la casse sur le titre) | Effectif |
|---|---|---|---|
| 1 | `ptb_to_live` | `PTB[\s-]*to[\s-]*Live` ou `^Developer Update \| (.+) PTB$` | 14 |
| 2 | `dev_update` | `^(Developer Update\|Dev Update\|Design Preview\|Dev Message)\b` ou `\| Developer Update$` | 46 |
| 3 | `other` | pas de version, ou `Patch Notes Preview\|Release by Timezones\|Steam test build\|Survey\|infrastructure test\|is now closed` | 460 |
| 4 | `ptb` | `\b(PTB\|Public Test(ing\| Build)\|Player Test Build)\b` | 62 |
| 5 | `live` | le reste (version présente) | 159 |

J'ai relu à la main les 281 titres versionnés ou classés. Après le plancher : **0 erreur de
classe sur 150 titres**. Avant le plancher, il n'y a pas d'erreur de classe, mais le typage
chapitre / mid-chapter est faux (§1.4).

### 1.4 Type de patch live

Ordre : `backend` (`backend`) > `hotfix` (`hot\s*fix`) > `bugfix` (`bug\s*fix`) > suffixe de
version en lettre → `hotfix` > version `X.Y.0` : `mid-chapter` si `mid[\s-]*chapter` dans le
titre, sinon `chapter` si le titre porte un nom (§1.5) ou si le contenu contient
`new (killer|survivor)`, sinon `mid-chapter` > sinon `bugfix`.
Répartition des 159 notes live : bugfix 97, chapter 30, mid-chapter 19, hotfix 11, backend 2.
Après le plancher, aucune erreur constatée. Avant, les chapitres 1.2.0 (Halloween), 3.2.0
(Stranger Things) et 3.4.0 (Cursed Legacy) sortent en mid-chapter, faute de nom au format
`|`. Inversement, `5.1.0` sort en `chapter` alors que sa PTB est titrée Mid-Chapter : le repli
`new (killer|survivor)` sur le contenu se déclenche sur du texte courant. Correction : limiter ce
repli aux **titres de section**, et reprendre en priorité le type porté par le titre de la PTB
de même version. **Proposition** : une table manuelle `version → type, nom` pour l'historique d'avant le
plancher, recoupée avec la liste des chapitres du site officiel.

### 1.5 Nom de chapitre

Extrait **seulement** des titres à barre verticale. Pour chaque segment séparé par `|` : retirer
la version, puis les libellés
`PTB|Public Test Build|Player Test Build|Patch Notes?|Release Information|Update|Mid-?Chapter|Bug ?fix( Patch)?|Hotfix|Backend|All you need to know`.
Rejeter le segment s'il est vide, s'il commence par `(` ou s'il contient `now live|is live`. Le
premier segment restant donne le nom.
Résultat : 26 noms corrects, 0 faux positif. Exemples : `Terrifier`, `Resident Evil: PROJECT W`,
`All-Kill: Comeback`, `Stranger Things Chapter 2`. Pour les PTB-to-Live : le nom suit `|` ou `:`
(« The Terrifier », « The Slasher »), ou c'est le libellé du *Developer Update* (« Tools of
Torment », « November 2023 »).

### 1.6 Conventions de titre par époque

| Époque | Live | PTB |
|---|---|---|
| 2016–2017 | prose : `Dead by Daylight patch 1.0.2 is now live!`, `Update 1.0.4`, `PATCH 1.3.0 is on!` | `Public Test Build Access - 1.1.2 Patch`, `Opening Public Testing for 1.2.0 Patch` |
| 2018–2019 | `THE MID-CHAPTER 2.1.0 UPDATE IS LIVE!`, `Patch Notes \| 3.1.1`, `The Cursed Legacy - 3.4.0 Release information` | `Player Test Build \| Patch Notes 2.3.0`, `PTB update 2.0.1a` |
| 2020–2021 | `3.5.1 Update Patch Notes`, `HOTFIX 3.5.2`, `RELEASE INFORMATION \| 4.1.0`, `4.1.3 \| Bugfix Patch`, `Bugfix Patch: 5.0.1` | `3.6.0 \| Player Test Build \| All You Need To Know` |
| 2022–2026 | `V \| Bugfix Patch` (66), `V \| <Nom>` (16), `Update V \| Bugfix Patch` (11, 2023-24), `V \| Mid-Chapter` (7), `V \| <Nom> Patch Notes`, `10.2.2a Backend Bugfix Patch`, `10.0.1` (nu) | `V \| PTB` (16), `V \| PTB Patch Notes` (12), `Update V \| PTB`, `10.3.0 \| Terrifier PTB Patch Notes` |
| Deltas PTB→live | — | `Developer Update \| <Nom ou Mois AAAA> PTB` (2023-25, 11), `PTB to Live changes: The Slasher`, `Developer Update \| 10.2.0 PTB to Live Changes`, `PTB-to-Live Update \| The Terrifier` |

### 1.7 Clés, collisions et rattachement

Collisions `(version, canal)` mesurées sur les notes live et PTB :
- `7.5.0 live` : `Update 7.5.0 | Alan Wake` (2024-01-30) et `7.5.0 | Hotfix` (2024-01-31, Steam
  seulement, 1 ligne). Seule collision après le plancher.
- `1.2.0 live` : deux annonces sans contenu (2016).
- `2.1.0 ptb` : deux annonces de la même PTB (2018).

**Proposition de modèle :**
- `release` : `(version, canal)` **unique**, avec `canal ∈ {live, ptb}`, plus `type`, `nom` et
  `date` (première note du couple).
- `source_note` : `gid` unique et `content_hash`. Elle est liée en N-1 à une `release` principale,
  N-N si le titre porte plusieurs versions. Elle porte un `doc_kind` :
  `main | hotfix | ptb_to_live | release_info`. Les notes d'une même release sont ordonnées par
  `date` : le hotfix 7.5.0 est un second document `hotfix` sur la release `7.5.0 live`.
- **PTB-to-Live sans version** : version = celle de la première note live `X.Y.0` publiée à la
  même date ou après. Vérifié sur 14/14 : écart de 1 à 12 jours, aucune ambiguïté.
- **Date live d'une version** = `date` de la note `main` de la release live. Elle sert à convertir
  un intervalle en versions (F1).

---

## 2. Couverture

### 2.1 Statut d'une note live

- `stub` : contient un renvoi (`full patch notes|patch notes here|kb/patchnotes|for patch notes|see this post|check them all here|full list|dbd\.game/|bit\.ly/|our full blog post|forum\.deadbydaylight\.com/en/kb`)
  **et** moins de 15 lignes de changement.
- `minimal` : moins de 3 lignes de changement. Ce sont surtout de vrais petits correctifs :
  `6.7.2`, `7.1.2a`, `7.5.0 hotfix`, `8.1.1a`, `10.1.2a`. (`10.2.2b`, 6 lignes, est `complete`.)
- `complete` : le reste.

### 2.2 Par version (séquence)

La détection se fait par **trou de séquence**, pas par item. Pour chaque `maj.min`, on liste les
patchs live présents de `0` au maximum observé.

| Période | Live complètes | Stubs / minimales | Versions sans aucune note live Steam |
|---|---|---|---|
| 1.x (2016-17) | 1.0.2 | 1.0.1, 1.0.4, 1.0.5, 1.1.2, 1.2.0, 1.2.1, 1.3.0, 1.5.0 | 1.0.0, 1.0.3, 1.1.0, 1.1.1, 1.4.0 |
| 2.x (2018-19) | — | 2.1.0, 2.7.0 | 2.0.0, 2.2.0–2.6.0 |
| 3.x (2019-20) | 3.1.1, 3.5.1, 3.5.2, 3.7.0, 3.7.1, 3.7.2 | 3.2.0, 3.3.2, 3.4.0, 3.6.1 | 3.0.0, 3.1.0, 3.3.0, 3.3.1, 3.5.0, 3.6.0 |
| 4.x (2020-21) | 4.3.1, 4.5.2, 4.7.1, 4.7.2 | 4.1.0–4.1.3, 4.3.0, 4.5.0, 4.7.0 | 4.0.0, 4.2.0, 4.4.0, 4.5.1, 4.6.0 |
| 5.x (2021-22) | 5.0.1, 5.0.2, 5.1.0, 5.2.1, 5.2.2, 5.3.2, 5.5.1, 5.5.2, 5.6.2, 5.7.1, 5.7.2 | 5.3.0a, 5.7.0 | 5.0.0, 5.2.0, 5.3.1, 5.4.0, 5.5.0, 5.6.0, 5.6.1 |
| 6.0.x | 6.0.1, 6.0.2 | — | **6.0.0** (seulement « The Roots of Dread Chapter is now available ») |
| 6.1.0 → 10.3.1 | toutes | 6.7.2, 7.1.2a, 7.5.0 hotfix, 8.1.1a, 10.1.2a (courtes par nature) | **9.3.1** |

Par année, en notes live `complete` / notes live : 2016 1/8, 2017 0/1, 2018 0/1, 2019 1/5,
2020 6/12, 2021 9/12, 2022 20/21 (la manquante, 5.7.0, est avant le plancher), 2023 25/27,
2024 24/26, 2025 22/22, 2026 23/24. Depuis le plancher, les seules notes non `complete` sont
`minimal` par nature : 6.7.2, 7.1.2a, 7.5.0 hotfix, 8.1.1a et 10.1.2a, avec 1 ou 2 lignes réelles.

**Plancher : `6.0.1` (2022-06-16).** Trous connus après le plancher :
- `9.3.1` : absent de Steam, aucune mention dans le corpus.
- Des hotfix nommés `HF2` sont cités sans note propre (`6.3.1` : « HF2 » ; `10.1.2a` : « following
  HF2 »). Steam ne les publie pas tous. À partir de Steam seul, on ne distingue pas une version
  sautée d'une version jamais publiée.
- `10.0.1` annonce un changement de perk différé (« CHANGE WILL BE IMPLEMENTED IN BUGFIX PATCH 3 »).
  Le texte parle d'une version future : il faut un drapeau `deferred` sur la ligne.

**Conséquence pour Q4** : le MVP sur Steam seul couvre de `6.0.1` à aujourd'hui (4,5 ans, 114
notes live). Avant le plancher, au moins 53 versions live n'ont pas de note complète sur Steam :
30 n'ont aucune annonce et 23 n'ont qu'un stub ou une note minimale. La séquence ne voit pas non
plus les hotfix suffixés jamais annoncés. Il faut donc une autre source (Wayback des forums).

---

## 3. Balisage BBCode par époque

Inventaire des balises sur les notes live, PTB et dev updates (`taginv.py`) :

| Époque | Structure | Particularités |
|---|---|---|
| 2016 | texte brut, titres en CAPITALES sans balise (`BALANCE CHANGES`), une ligne par changement, sans puce ; `[h1]` isolé ; `[img]URL[/img]` ; `[url=forum]` | signature (`MC`) et prose finale mêlées aux correctifs |
| 2017 | stubs avec `[url]` | — |
| 2018 | `[h1]` = sections ; sous-titres en **texte brut** (`Perks`, `Miscellaneous`) suivis de `[list]` ; `[*]` **sans `[/*]`**, parfois en milieu de ligne (`… range. [*]They now specify…`) ; préfixe `Perk: texte` | `[b] Global Changes [/b]` comme sous-titre |
| 2019 | sections en `[b]X[/b]` seul sur sa ligne ; `[list][*]` sans `[/*]` ; arrivée de `{STEAM_CLAN_IMAGE}` ; `[url=…][img]…[/img][/url]` | — |
| 2020 | `[h1]` sections + `[h2]` sous-sections (`The Doctor changes`) ; sous-titres en `[b]` (noms de maps) ; préfixes `Feature - `, `Content - ` ; annotations `(up from 10%)` / `(down from 2%)` (8) ; `[h3]` pour le planning par plateforme | `[h2]` contenant un saut de ligne |
| 2021 | `[h2]`/`[h3]` avec `[b]` dedans ; premières annotations `(was …)` (18) | — |
| 2022 | `[h2] Features / Content / Bug Fixes / Known Issues`, `[h3]` thématiques ; bloc de perk = `[b]Nom[/b]` + `[list]` ; `Dev note` en `[i]` (18) ; `(was …)` (81) | — |
| 2023–2024 | même modèle, `Update V` dans le titre ; `[h4]` (PTB 7.4.0) ; marqueur `(NEW)` (22 puis 62) ; section `Public Test Build (PTB) Adjustments` ; `(was …)` jusqu'à 639 par an | `[CHANGE]`, `[NEW]`, `[REVERTED]`, `[REWORKED]` en texte : **seulement dans les dev updates** (415 occurrences), jamais dans les notes de patch |
| 2025–2026 | éditeur Steam récent : **tout bloc dans `[p]…[/p]`**, `[list][*][p]…[/p][/*]`, `[h2][b]…[/b][/h2]` ; bloc de perk = item de liste en gras + listes imbriquées sur 3 niveaux ; `(was …)` et `(NEW)` en `[i]` ; `Dev note:` en `[p][i]` (125 en 2026) ; `[img src="{STEAM_CLAN_IMAGE}/…"][/img]` ; `[table]` (1 dev update, 2025) ; puces `o    ` en texte dans `[p]` (9.1.1) | sections `Important`, `Changes from PTB`, `Known Issues` |

Annotations exploitables, comptées dans les notes versionnées :
`(was …)` 1 806 au total, de 0 en 2016-2020 à 639 en 2024. `(NEW)` 217. `(up from` / `(down from`
20. `X → Y` / `->` 17. `Dev note` 180. `Known Issues` 88.

Images : `{STEAM_CLAN_IMAGE}` est un gabarit Steam, à réécrire en
`https://clan.akamai.steamstatic.com/images` au rendu. Les images sont des nœuds `image` de
l'arbre, jamais du texte. Certaines viennent d'un CDN tiers (`us.v-cdn.net`, l'ancien forum).

---

## 4. Algorithme : BBCode → arbre

### 4.1 Tokenisation

Balises reconnues, insensibles à la casse :
`p, h1–h6, b, i, u, s, strike, list, olist, *, url, img, hr, table, tr, td, th, quote, code, noparse, spoiler, previewyoutube, video`,
avec attribut `=val` ou ` attr="…"`. **Tout autre crochet est du texte** : `[NEW]`, `[EDITED]`,
`[object …]`.

### 4.2 Machine à états (un passage, pile de titres et pile d'items)

- **Ligne logique** : accumulateur de segments `(texte, gras, italique)`. Elle est vidée sur toute
  balise de bloc (`p`, `hN`, `list`, `olist`, `*`, `hr`, `table/tr/td`, `quote`, `code`, `img`)
  et sur `\n`. Exception : dans `[hN]`, `\n` devient une espace.
- **Titres réels** `[hN]` → nœud `heading`, niveau N. On empile après avoir dépilé tout titre de
  niveau ≥ N **et tout pseudo-titre**.
- **Listes** : `[list]` incrémente la profondeur, `[/list]` la décrémente et purge la pile d'items
  au-delà (`del item_stack[depth:]`). `[*]` ouvre un item à la profondeur courante, même sans
  `[/*]` et même hors liste (profondeur 1). Le parent d'un item de profondeur d est le dernier
  item ouvert de profondeur d-1, sinon le titre courant. Dans un item, `[p]` ne crée pas de
  ligne pour le premier paragraphe. Les paragraphes et lignes suivants deviennent des
  **continuations**, enfants de l'item (d+1).
- **Pseudo-titres** : une ligne de profondeur 0, hors liste, ≤ 90 caractères, sans `.`, `!`,
  `?` ou `,` final, qui remplit l'une de ces conditions :
  - entièrement en gras ou souligné, au niveau titre réel + 0,5 ;
  - en CAPITALES (au moins 4 lettres, au plus 6 mots), au niveau + 0,5 ;
  - libellé de section connu (§5) de 4 mots au plus, sans gras, au niveau + 0,75. Il n'est
    retenu **que si son premier enfant est un item de liste**, sinon il redevient un paragraphe
    et ses enfants remontent. Exemple d'erreur évitée : « Adjusted certain matchmaking values » (1.0.2).
- **Paragraphe d'introduction** : un paragraphe de profondeur 0 suivi **immédiatement** d'une
  liste (aucune image ni autre bloc entre les deux) devient le parent des items de premier niveau
  de cette liste, s'il finit par `:` ou s'il fait au plus 60 caractères sans `.`, `!` ou `?`
  final. L'introduction prend fin avec sa liste. Exemples : 8.1.0 `Autodidact:` + `[list]`,
  8.6.0 `… retain some progress including:` + `Bloodpoints`, `Match XP`. L'analyse (§6.2) défait
  ce rattachement si le paragraphe n'est pas une tête de bloc (voir « Paragraphe suivi d'une
  liste »).
- **`[img]`** → nœud `image` (attribut `src` ou contenu), sans texte.
  `[previewyoutube]`/`[video]` → ignorés.
- Texte : `html.unescape`, ` ` → espace, espaces fusionnés.

### 4.3 Nœuds produits

`heading | pseudo | item | para | image`. Champs : `text`, `level`, `depth`, `bold_prefix`
(premier segment gras s'il ouvre la ligne), `all_bold`, `all_italic`, `children`, `parent`.

### 4.4 Test sans perte (mesuré)

Deux oracles indépendants de la machine à états, sur les 235 notes `live`, `ptb` et `ptb_to_live` :
1. **Séquence de lignes** : extraction par regex (remplacer les balises de bloc par `\n`, retirer
   les balises en ligne, découper, normaliser), comparée à la séquence des textes de nœuds en
   ordre DFS. Résultat : **235/235 identiques**, en ordre et en multiplicité.
2. **Flux de caractères** : le brut, débarrassé de *toute* séquence `[…]` de forme balise
   (balises inconnues comprises) et des blancs, comparé à la concaténation des nœuds traitée de
   la même façon. Résultat : **235/235**.

Bugs que ce test a fait sortir pendant le prototypage : une pile d'items non purgée à `[/list]`
(ordre faux dans 6.7.0 et 7.7.0) et un titre `[h2]\nFEATURES…` perdu (3.5.0).
Limite : l'oracle 1 partage la liste des balises de bloc avec le parseur. L'oracle 2 garantit
qu'aucun texte n'est perdu ni dupliqué, pas que le découpage est sémantiquement juste.

---

## 5. Sections : vocabulaire et correspondance

### 5.1 Deux axes distincts

- **Rôle**, porté par **n'importe quel ancêtre**, avec la priorité
  `known_issue > ptb_delta > ptb_fix > bugfix > meta > change`. Exemple : `Bug Fixes > Perks` →
  rôle `bugfix`.
- **Catégorie**, portée par le **titre topique le plus profond**. Exemple : `Bug Fixes > Perks` →
  catégorie app `correctifs`, sujet `competences`. Le sujet est conservé pour filtrer les
  correctifs par thème.

### 5.2 Règles (première qui correspond, sur le libellé en minuscules, `:` final retiré)

Un libellé qui commence par `hex:|boon:|scourge hook:|invocation:|teamwork:` est un **élément**,
jamais une section.

Dans la règle fourre-tout `systemes`, les mots courts sont bornés en tête (`\btome`, `\bquest`,
`\brift`, `\brank`, `\bgrade`, `\bhook`, `\bhatch`, `\bmori`), pluriels et dérivés admis
(`Rifts`, `Ranked`) : sans borne, `Franklin's Demise` (`rank`), `Memorial Flower` (`mori`) ou
`High Current Upgrade` (`grade`) devenaient des libellés de section et perdaient leur élément.

| Rôle / catégorie | Regex |
|---|---|
| `known_issue` | `^known issues?\b` |
| `ptb_delta` | `public test build \(ptb\) adjustments\|^ptb adjustments\|^changes from (the )?ptb\|^ptb changes\|^changes since (the )?ptb\|^post-ptb` |
| `ptb_fix` | `^ptb bug ?fix\|^(bug )?fixe[sd] from (the )?ptb` |
| `bugfix` → `correctifs` | `bug ?fix\|^fixes$\|^bugs?$` |
| `meta` | `^(release (schedule\|information)\|patch notes?\|release notes?\|schedule\|planned\|steam\|windows store\|ps4\|ps5\|playstation\|xbox\|switch\|nintendo switch\|stadia\|all platforms\|egs\|epic games store\|addendum\|update releases)\b` |
| `nouveau-contenu` | `^new (killer\|survivor\|map\|chapter\|realm\|content\|original\|licensed)\|^new (killer\|survivor) perks?\|^(killer\|survivor\|map)\s*:` |
| `add-ons` | `add-?ons?\b` |
| `competences` | `\bperks?\b\|\bhex\b\|\bboon\b` |
| `offrandes` | `\bofferings?\b` |
| `objets` | `\bitems?\b\|flashlights?\|med-?kits?\|toolbox\|fog vials?\|\bkeys?\b` |
| `maps` | `environment\|\bmaps?\b(?! of the\b)\|(?<!\bof the )\brealms?\b\|level design\|\btiles?\b\|layout` |
| `systemes` | `^(the )?archives?\b` (doit précéder la règle suivante) |
| `tueurs` | `^the [a-z' ]+$\|\bkillers?\b\|\bpower\b\|\bthe [a-z]+\b.*(changes\|update)` |
| `survivants` | `\bsurvivors?\b` |
| `evenements-modes` | `\bevents?\b\|\bmodes?\b\|2v8\|chaos shuffle\|lights out\|modifier\|haunted by daylight\|anniversary\|bone chill\|blood moon\|halloween\|custom (games\|matches)` |
| `interface-confort` | `\bui\b\|\bux\b\|\bhud\b\|user interface\|quality of life\|\bqol\b\|accessibility\|audio\|sound\|music\|localization\|settings\|controls?\|store\|lobby\|menu\|onboarding\|tutorial\|visuals?\|graphics\|animations?\|cosmetics?\|characters?$\|vfx\|camera\|discord\|friends\|social\|platform\|performance\|optimi[sz]ation\|auras customization\|loadouts?\|spectat` |
| `systemes` (fourre-tout) | `balanc\|gameplay\|systems?\|features?\|mechanics?\|progression\|bloodweb\|…\|bots?\|\bmisc(?:ellaneous)?\b\|general\|\bothers?\b\|changes\|updates?\|content\|important` |

Garde-fous du parseur v5 :

- **Noms d'add-ons.** `Map of the Realm:` (add-on de The Knight, 8.1.0) n'est ni une map ni un
  royaume : `map` suivi de `of the`, ou `realm` précédé de `of the`, ne compte pas. La forme
  entièrement ancrée (`^…map…$`) a été écartée : elle perdait une dizaine de vrais libellés
  (`Treatment Theatre map update`, `Eyrie of Crows Map`, `Autohaven Wreckers Realm`…). `misc` et
  `other` sont des mots entiers : `Mischief List`, `Mother-Daughter Ring` ou `… another player`
  ne sont plus des libellés de section (ce qui rendait leur ligne muette pour le rattachement).
- **DLC.** Un libellé `… DLC …` (`Halloween DLC Changes` 9.4.0, `Hellraiser DLC Changes` 9.0.0)
  est générique (`autre`) : il annonce ce que devient le contenu d'un DLC (perks généralisés, map
  retirée), ni un événement ni un système.
- **Mécaniques d'un killer.** Sous un chemin dont le propriétaire est un killer, un libellé de
  catégorie `systemes` ou `evenements-modes` (`Basekit`, `The Knight - Basekit`, `Main Event`,
  `Style Ranks`) prend `tueurs` (ou garde `nouveau-contenu` sous une section `New …`), sauf
  s'il nomme un système global (`bots`, `matchmaking`, `bloodweb`, `bloodpoints`, `archives`,
  `tome`, `rift`, `progression`, `cross-play`, `anti-cheat`, `dedicated servers`, `shrine`) :
  `New Killer: The Slasher > Bot Improvements` reste `systemes`.

**Proposition** : les libellés purement génériques (`content`, `features`, `misc`, `general`,
`other`, `changes`, `updates`, `content updates`, `important`, `balance`, `gameplay features`)
doivent donner `autre`, et non `systemes`. Depuis le plancher, 5,5 % des lignes de changement
(220 sur 4 012) n'ont qu'un titre générique au-dessus d'elles.

Le rôle d'un titre ne dépend pas que de son libellé : la zone PTB (§5.5) l'impose à des titres
frères qui ne la nomment pas.

### 5.3 Fréquences (titres réels, notes live)

`bug fixes` h2 120 · `content` h2 80 · `perks` h3 67 · `characters` h3 65 · `ui` h3 60 ·
`known issues` h2 56 · `environment/maps` h3 55 · `audio` h3 53 · `misc` h3 50 · `features` h2 49 ·
`bots` h3 33 · `platforms` h3 28 · `release schedule` h2 27 · `archives` h3 26 · `killer updates` h3 26 ·
`survivor perk updates` h3 19 · `killer perk updates` h3 16 · `changes from ptb` h2 14 ·
`public test build (ptb) adjustments` h2 13 · `quests` h3 10 · `the <killer>` h3 (Knight, Hag, …).
Pseudo-titres les plus fréquents : `perks` 31, `add-ons` 22, `audio` 20, `environment/maps` 17,
`characters` 16, `new survivor perks` 9, `killer power` 8, `basekit` 8, puis des noms d'éléments
(`the ghoul`, `decisive strike`, `dark arrogance`…). Le vocabulaire complet est dans
`out/headings.tsv`.

### 5.4 Sections qui mélangent

- `Content` (h2 2022+) : contient tout (nouveau contenu, mises à jour, parfois des correctifs,
  comme dans 7.1.2 `Content / Level Design` qui n'a que des « Fixed… »).
- `Characters` sous `Bug Fixes` : correctifs visuels de personnages **et** comportements de
  pouvoirs de killers.
- `Features` : systèmes, interface et modes mêlés.
- `Important` (9.6.0) : un avertissement de téléchargement et de vrais changements (« The Legion
  has been re-enabled », pondération des maps).
- `Changes from Release` (10.0.1) : modifications d'un contenu sorti la semaine précédente.
- Titres mal emboîtés : 10.0.1 place `Event` en h3 sous `NEW SURVIVOR: SHANE…` (h2) ; 10.1.0 met
  `Killer perk updates` sous `New Survivor: Aurora`. Le titre le plus proche fait foi (§7, règle
  `section_new`).

Mesure : **99,9 %** des lignes de changement des notes live non-stub (9 897 / 9 906) ont une
section correspondante. Ce chiffre est optimiste à cause du fourre-tout : voir 5,5 % ci-dessus.
Les 9 lignes sans section sont des notes sans aucun titre (10.1.2a, hotfix courts).

### 5.5 Zone PTB d'une note live

Un titre `Changes from PTB` n'emboîte pas toujours ce qu'il annonce. En 10.0.0, c'est un h2 vide
suivi d'un h2 frère `New Killer: The Slasher` qui porte les écarts PTB → live (`Coroner's Coffee:
Haste decreased to 8% (was 13%)`, 13 % n'ayant existé qu'en PTB) et 52 correctifs de la PTB.
D'autres notes rangent après le marqueur un second `Bug Fixes`, qui corrige la PTB.

Règle, appliquée à chaque suite de titres frères (`PtbZone`) :

- la zone s'ouvre sur un titre `ptb_delta` ou `ptb_fix` **vide** (aucun contenu propre), ou placé
  **après un `Bug Fixes` de même niveau** ;
- elle couvre les titres frères suivants, et tout ce qu'ils contiennent : un frère `Bug Fixes`
  (ou `PTB Bug Fixes`) y prend le rôle `ptb_fix`, tout autre frère le rôle du marqueur ;
- elle se ferme sur `Known Issues` ou un titre de planning (`meta`) ;
- un marqueur **avec contenu** qui précède le premier `Bug Fixes` de la note n'ouvre pas de
  zone : en 6.7.0, 6.1.0, 6.4.0 et 5.1.0, le `Bug Fixes` qui suit est le seul de la note et décrit
  le live. La zone ne s'étend jamais jusqu'à la fin de la note.
- Priorité des rôles inchangée (§5.1) : un `Bug Fixes` **emboîté** sous un titre de la zone
  hérite de `ptb_delta` (10.0.0 : les 52 correctifs de `New Killer: The Slasher > Bug Fixes`),
  comme les 15 `Bug Fixes` emboîtés sous `PTB Adjustments` / `Changes from PTB` de 7.7.0 à 10.3.0.

Effet sur l'archive (notes live, blocs) : 10.0.0 change 35 → 16, bugfix 151 → 99, ptb_delta
0 → 71 ; 9.6.0 bugfix 123 → 109, ptb_fix 0 → 14 ; 9.5.0 change 87 → 84 (`Feature Updates`),
bugfix 137 → 114, ptb_fix 0 → 23 ; 9.2.0 bugfix −37 ; 8.0.0 −32 ; 8.2.0 −14 ; 7.4.0 −29 ;
7.6.0 −18 (`PTB BUG FIXES`) ; 7.1.0 change −14 (`Perk Updates` après `PTB Adjustments`) ; 5.1.0
`PTB Bugfixes` −9. Aucune autre note ne change, aucun rattachement de patch ni élément découvert
ne bouge. 6.7.0 (témoin) : inchangé.

### 5.6 Changements live rangés dans la zone PTB

La zone PTB ne porte pas que des écarts PTB → live. En 9.5.0, `Changes from PTB > Killer Updates >
The Ghost Face` annonce « Survivors can now reveal Ghost Face more accurately while he is within 18
meters », alors que la note PTB 9.5.0 ne change pas The Ghost Face (elle n'en corrige qu'un bug) :
c'est un changement du live, publié dans la zone parce qu'il arrive après la PTB.

Règle (`PtbZoneLiveChanges`) : une **passe du rejeu complet**, après l'analyse de toutes les notes,
indépendante de leur ordre d'arrivée. Un bloc `ptb_delta` d'une note live (hors annonce PTB-to-Live)
devient `change`, nature `unclassified`, règle `ptb_zone_live`, si toutes ces conditions tiennent :

- une note PTB de même version existe ; sinon rien ne change ;
- son chemin désigne un élément ; un bloc sans élément reste `ptb_delta` ;
- aucun élément de sa **famille** (éléments du chemin et leurs propriétaires successifs dans le
  référentiel) n'est touché par la PTB : familles des chemins de ses blocs `change`, et contenu
  qu'elle introduit (chemins et mentions de ses blocs `section_new`) ;
- aucun n'est introduit par la note live elle-même (`section_new`) : un contenu nouveau n'a pas de
  valeur live antérieure ;
- l'élément cible (dernier du chemin) n'a pas déjà un bloc `change` dans le corps de la note live :
  le changement est alors visible, la zone ne fait que le répéter.

Les correctifs de la zone (`ptb_fix`) ne basculent jamais : un bug n'est pas annoncé comme un
changement, son absence de la PTB ne prouve rien. Un bloc basculé ne produit pas d'état complet.

Précision avant rappel. La règle par élément seul faisait basculer 58 blocs, dont des écarts PTB
avérés : la PTB rattache souvent ses changements au killer sans résoudre l'add-on (`The Shape's
Add-Ons`, 9.2.0 ; `Updated Killer: The Onryo`, 7.1.0, où « TVs turn back on in 45 seconds » corrige
la PTB), et décrit les add-ons d'un killer nouveau (The Good Guy 7.4.0 « (Was 30%) », The Knight
6.4.0) ou une carte nouvelle (Toba Landing 7.0.0). La famille et le contenu introduit ramènent à
8 blocs ; la garde du corps écarte les 4 de 8.7.0 (Babysitter, Batteries Included, Game Afoot, The
Singularity, déjà changés dans le corps).

Effet sur l'archive (235 notes rattachées) : 4 blocs basculent, tous en 9.5.0, relus un à un et
justes : The Ghost Face (2 blocs), « "The Serpent" - Soot » (rattaché à The Wraith, l'add-on n'étant
pas résolu ; la PTB n'en mettait à jour que la description) et Low Profile (« enabled multiple
triggers per Trial », la PTB n'en corrigeait qu'un bug). `ptb_delta` 992 → 988, `change` +4.
Rappel perdu, assumé : la famille garde en `ptb_delta` des blocs dont le nom n'apparaît pas dans la
PTB mais dont le killer y change — Trick Blades (9.5.0, désactivé en PTB puis refondu), Scratched
Mirror (9.2.0), Ultrasonic Speaker et Vital Targeting Processor (8.3.0), Trick Pouch et Bloody Boa
(5.1.0).

---

## 6. Rattachement ligne → élément

### 6.1 Formes observées

| Forme | Exemple | Époque |
|---|---|---|
| Titre « The X » | `[h3]The Hag[/h3]`, `Killer Rework - The Nightmare`, `Killer Adjustments - The Blight`, `The Terrifier Balance & QoL Changes` | 2020+ |
| Titre `New Killer/Survivor/Map: Nom` | `New Killer: The Terrifier`, `New Survivor - Taurie Cain`, `New Map: Hartshorne Mall`, `New Perk - Hubris` | 2022+ |
| Groupe gras avant une liste | `[b]Thanatophobia[/b]` + `[list]` | 2022–2024 |
| Item gras avec sous-liste | `[*][p][b]Best Gift Ever[/b]:[/p][list]…` | 2025+ |
| Préfixe gras en ligne | `[b]Bike Horn[/b]: We've increased…`, `[b]Toxic Waste - Range increased…[/b]` | 2025+ |
| Préfixe texte `Nom: ` / `Nom - ` | `Tinkerer: When a generator…`, `Hex: Ruin redesigned: …`, `Moldy Electrode add-on: …`, `"Order" - Class I add-on: …`, `Addon Kaneki's Wallet: …` | 2018–2025 |
| Suffixe entre parenthèses | `This is Not Happening (Rework)`, `Cat Block (Nightmare)`, `Unique Wedding Ring (Very Rare):` | 2024+ |
| Mention libre | `Fixed an issue where The Terrifier's footstep…`, `…using Slice and Dice next to a window could disable The Good Guy's Power` | tous |
| Renommage | `Second Wind - Steve Harrington Perk (was Renewal)`, `Anti-Exhaustion Syringe (renamed Anti-Hemorrhagic Syringe)`, `Scrapped Tape: Name changed to Iridescent Queen` ; depuis le parseur v4 aussi `Sole Survivor is now Down to the Last` (ligne entière, 9.0.0 et 9.4.0) et `Down to the Last [Sole Survivor] (Rework)` ; depuis la découverte après v5, la tête d'add-on `Sharpened Mount (was Chain Mail Fragment):` | 13 lignes (v0) ; 20 alias distincts (v4) |

### 6.2 Règles (dans l'ordre)

1. **Élément propre** d'une ligne (`own`) :
   - titre ou pseudo-titre : d'abord une correspondance au référentiel de killers (plus long
     match), puis `^(?:.*?[-–:]\s*)?(the [a-z][\w'’-]+( [a-z][\w'’-]+)?)('s)?( changes|updates?|power|add-?ons?|basekit)?:?$`,
     puis `^new (perk|survivor|map|realm|item|offering)\s*[-–:]\s*(.+)$` ;
   - item ou paragraphe **entièrement gras**, ≤ 60 caractères, sans `.` final → son texte ;
   - **préfixe gras** suivi de `:` / `-` / `–` → le préfixe ;
   - préfixe texte : `^((Hex|Boon|Scourge Hook|Invocation|Teamwork)\s*:\s*)?([A-Z"'][\w'’"&.\- ]{1,40}?)\s*(:|\s[-–]\s)\s*\S`, au plus 6 mots.

   Normalisation : retirer `New Killer: `, `Addon `, ` add-on`, une rareté en tête suivie d'un
   tiret (`Common – Trick Pouch`, 9.5.2 : le nom est ce qui suit, pas `Common`), et les suffixes
   `(Rework|NEW|Very Rare|…|<Killer>)`. Sans cette règle, `Common`, `Uncommon`, `Rare` et
   `Visceral` devenaient des add-ons découverts, cités ensuite comme mentions dans 38 notes
   rattachées (« in some rare cases ») ; les vrais add-ons (Trick Pouch, Bloody Boa…) sont
   découverts à leur place et rattachent aussi les lignes de 5.1.0 (`Trick Pouch: Adds 4 knives`). Rejeter si le nom commence par un verbe ou un mot outil
   (`Added|Removed|Reworked|Changed|Increased|Decreased|Reduced|Fixed|Updated|Improved|New|Note|Reverted|Now|This|When|While|If|Each|All|Survivors?|Killers?`),
   ou si c'est un libellé de section (`Power`, `Perks`, `Basekit`, `Steam`…).
2. **Héritage** : une ligne sans élément propre hérite de celui de son plus proche ancêtre (item,
   pseudo-titre, titre). Un titre réel **remplace** l'héritage. Grâce au dépilage des
   pseudo-titres par les titres réels (§4.2), un `Bug Fixes` qui suit un pseudo-titre `The
   Xenomorph` n'en hérite pas.
3. **Mentions** (`mention`) : correspondance du référentiel (noms courants **et alias**, plus long
   match d'abord, bornes de mot) sur les lignes restantes, surtout les correctifs. Une ligne peut
   en porter plusieurs. Le lien est faible : affichage et recherche, pas l'état net.
4. **Chemin d'éléments, pas élément unique.** Le prototype fait *remplacer* l'élément hérité par
   l'élément propre : sous `The Clown's Add-Ons`, `Cigar Box:` perd The Clown ; sous `New Killer -
   The Krasue`, la ligne hérite de `SPECIAL ABILITY: REGURGITATE` et perd The Krasue. La règle de
   production est un **chemin ordonné** `[propriétaire, sous-élément, …]` : chaque niveau qui
   résout un élément l'**ajoute** au chemin hérité au lieu de le remplacer. Exemples :
   `[The Clown, Cigar Box]`, `[The Krasue, Regurgitate]`, `[The Knight, (groupe add-ons)]`.
   Les libellés de mécanique (`Special Ability: X`, `Special Effect: X`, `Killer Power - X`,
   `Innate Skills`, `Basekit`) sont des sous-éléments, jamais des propriétaires. Un groupe sans
   add-on précis est marqué `granularite = groupe`.
5. **Libellés à exclure comme éléments** : `The Archives`, `Bot Improvements`, `Style Points` et
   autres titres de système. Le motif `the X` ne s'applique qu'après les règles de section (§5.2).
   Les raretés (`Common`, `Uncommon`, `Rare`, `Very Rare`, `Ultra Rare`, `Visceral`,
   `Iridescent`), `Event` et les familles de perk seules (`Hex`, `Boon`, `Scourge Hook`,
   `Invocation`, `Teamwork`) ne sont jamais un nom : `Common` (7.7.0) est un en-tête de groupe,
   `Invocation: Weaving Spiders` se lit en entier.

#### Règles de production (`NoteAnalyzer`, `ElementCandidates`, parseur v3)

- **Tête réduite au nom.** Un item ou paragraphe qui a des enfants et dont le texte n'est que
  `Nom`, `Nom:` ou `Nom (annotation)` (au plus 6 mots, sans `.`, `!`, `?` final, sans gras) est
  une tête **nue**. Elle rattache le bloc en mode strict : seul un élément du référentiel du bon
  type, ou un add-on du killer de la section, est accepté ; la découverte n'est permise que pour
  les add-ons, objets et offrandes, absents du référentiel. Une tête nue qui ne résout rien
  redevient une ligne de description (`Characters' Bio Pages`, 8.4.0 PTB, n'est pas un perk).
  Exemples rattachés : 7.0.0 `[*] Pop Goes the Weasel`, 6.7.0 `The Spirit`, 10.0.3
  `Cross-Examination`, 9.5.0 `Bead Maze` sous `The First's Add-Ons`.
- **Annotation de tête.** `(Rework)`, `(New Effect)`, `(renamed …)`, une rareté ou un nom de
  propriétaire d'1 à 3 mots (`Champion of Light (Alan Wake)`, `Unique Wedding Ring (Very Rare):`), suivis ou non
  de `:`, sont retirés du nom, ainsi que `(was Ancien nom)` (alias de l'add-on que la tête désigne
  si les deux noms sont propres, règle « Ancien nom en annotation » plus bas). 9.2.0
  `[b]Deerstalker[/b] [i](Rework)[/i]:` rattache Deerstalker.
- **Add-on nommé dans sa phrase.** `The Mural Sketch add-on now …` (8.6.0) : le nom qui précède
  `add-on` est l'élément propre, sous le killer de la section.
- **Nom composé à tiret.** Le rejet des noms qui commencent par un mot outil s'arrête au tiret :
  `All-Shaking Thunder` n'est pas `All …`.
- **Paragraphe suivi d'une liste.** Le paragraphe garde la liste (un seul bloc, lignes de
  profondeur 0 puis 1) s'il nomme un élément, ou s'il finit par `:` et qu'aucun item de la liste
  ne nomme un élément ni n'a d'enfants. Sinon il redevient une ligne et ses items reprennent leur
  place de frères, avec leur propre bloc (`The following perks were changed:` + `Iron Will: …`).
  Un paragraphe entièrement en italique suivi d'une liste n'est une note de dev que s'il n'a pas
  d'enfants : 8.0.0 `[i]Compound Thirty-Three[/i]` + liste est un add-on de The Blight.
- **Killers cités hors section.** Un bloc `change` sans titre thématique au-dessus (catégorie
  `autre` : libellé générique, inconnu ou absent), sans chemin, dont toutes les mentions sont des
  killers, prend la catégorie `tueurs` (12 blocs live depuis 6.0.1 : 8.6.0 `Terror Radius` ×2,
  killers réactivés, interface d'un pouvoir) ; les mentions restent faibles, le
  chemin reste vide (8.6.0 `Terror Radius` : The Hillbilly, The Blight).

#### Règles de production ajoutées par le parseur v4 (référentiel, doublons, renommages)

- **Résolution lâche.** Un nom résout d'abord exactement (avec et sans `The`), puis sous une
  forme lâche qui ignore le préfixe de famille (`Hex:`, `Boon:`, `Scourge Hook:`, `Invocation:`,
  `Teamwork:`) et les espaces : `Bloodrush` → Blood Rush, `Scourge Hook: Hangman's Trick` →
  Hangman's Trick, `Pain Resonance` → Scourge Hook: Pain Resonance. Les mentions lisent aussi la
  forme sans préfixe (au moins 2 mots). Un nom plus long qu'un personnage du référentiel, ou plus
  court, le désigne s'il est seul à correspondre (`Michonne Grimes` → Michonne).
- **`&` = `and`.** `NameNormalizer` lit `&` comme le mot `and` : `Barbecue & Chili`,
  `Barbecue and Chili` et le référentiel ne font qu'un élément. Les colonnes normalisées en base
  sont recalculées au chargement du seed (pas de migration).
- **Deux noms joints ne font pas un troisième élément.** `Surge and Scourge Hook: Pain Resonance`
  (7.5.0) ne découvre rien : un nom `A and B` / `A & B` dont une moitié est un élément connu ou
  une famille de perk seule n'est pas découvrable.
- **Objets d'un pouvoir.** Un objet découvert sous la section d'un killer (`The Terrifier >
  Special Items: Toys`, `The Lich > Hand of Vecna`) a ce killer pour propriétaire et le rôle
  `killer` ; un sous-titre `Special Items…` sous un killer garde la catégorie `tueurs`. Hors
  section de killer (`New Survivor Item: Fog Vial`), un objet reste un objet de survivant.
- **Objets de survivant sous un killer mal fermé.** Sous un titre d'objets de survivant
  (`Toolbox Add-On Updates`, `Survivor Items`, `Flashlight Add-ons`…), le killer resté dans le
  chemin (7.1.0, sous `Updated Killer: The Onryo`) n'est pas propriétaire : `Brand New Part` est
  découvert sans propriétaire, avec le rôle `survivor` (règle « Add-ons d'objets de survivant »
  plus bas). Depuis la règle de portée ci-dessous, ce killer et ce qui lui appartient sortent
  aussi du chemin hérité.
- **Adoption.** Un add-on découvert sans propriétaire (`Addons:`, 5.1.0) puis retrouvé sous la
  section de son killer prend ce killer : `Iridescent Photocard` et `Iridescent Photo Card` ne
  font qu'un add-on de The Trickster. Un add-on déjà `survivor` n'est jamais adopté par un killer.
- **Groupe d'élément pris pour un libellé.** Un pseudo-titre en italique qui nomme un élément
  (`[i]Friends 'Til the End[/i]`, 7.4.0) garde sa liste ; le nom suivant qui résout un élément
  et sa liste (`[i]Batteries Included[/i]`) redeviennent un bloc frère au lieu d'être absorbés.
  De même, un paragraphe à libellé gras qui ne nomme aucun élément connu ferme le groupe
  (`[b]Stranger Things Perks[/b] - …` après `[b]Made For This[/b]`, 7.4.0 ; §8.1).
- **Renommages en phrase.** Une ligne entière `Ancien is now Nouveau` dont les deux noms sont en
  majuscules initiales (9.0.0, 9.4.0 : `Sole Survivor is now Down to the Last`) donne l'alias
  `Ancien` sur l'élément `Nouveau`, qui doit déjà être connu (elle ne découvre jamais rien :
  `The Killer is now Undetectable.` n'est pas un renommage). L'ancien nom n'est pas soumis au
  garde-fou des libellés de section (`Sole Survivor` contient `Survivor`). Le nom entre crochets
  tolère une annotation finale : `Down to the Last \[Sole Survivor] (Rework)`.
- **Renommage en attente.** Un renommage dont le nouveau nom n'est pas encore connu à la note qui
  l'annonce est résolu après la première passe de l'archive (`ArchiveAnalyzer`), une fois tous
  les éléments découverts.

#### Règles de production ajoutées par le parseur v5 (rattachement hors tête)

Chaque règle laisse sa trace dans `block_elements.rule`. Aucune ne crée d'état complet : seule
une tête qui nomme l'élément le décrit (§8.1).

- **Killer porté aux libellés frères (`section_sibling`).** Un pseudo-titre qui ajoute un killer
  au chemin (`Killer Update - The Trickster`, 9.5.0) le transmet aux pseudo-titres frères suivants
  (`Summary`, `Basekit`, `Style Ranks`, `S-Rank`, `Main Event`, `The Trickster's Add-Ons`). La
  portée s'arrête au prochain titre réel, au prochain libellé de rôle (`Bug Fixes`, PTB…), de
  nouveau contenu ou générique, ou au prochain libellé qui nomme un autre élément que ce killer ou
  les siens (`The First`).
- **Tête `Add-Ons` sous un killer.** Une ligne `Add-Ons` / `Addons:` à enfants, sous un chemin de
  killer (6.7.0 The Oni et The Nightmare, 7.4.0, 10.1.0), est un libellé de section : chaque
  `Nom: …` en dessous devient son bloc et découvre l'add-on du killer.
- **Marque d'add-on (`heading`/`prefix`, sorte attendue `add-on`).** Sous un killer, une tête
  `Nom Add-On`, `Nom add-on:` ou `Addon Nom:` (`Scarlet Egg Add-On`, 6.7.0), ou un préfixe
  `Nom - texte` directement sous le killer (`Mother-Daughter Ring - …`, `Rusty Flute - …`,
  7.1.0), désigne un add-on : il est résolu ou découvert comme tel. Un libellé de pouvoir ou de
  mécanique (`Killer Power - …`), ou un état du pouvoir (`Vampire Form - …`, `Hidey-Ho Mode - …`,
  nom finissant par `Form`, `Mode`, `State` ou `Stance`) n'est pas concerné. Une famille entre
  guillemets suivie de sa variante (`"Order" - Class I add-on:`, 3.5.0 ; `"Discipline" - Class
  III:`, 7.6.0) est un add-on entier (règle « Famille entre guillemets » plus bas).
- **Add-on cité dans sa phrase (`sentence`).** Sous un killer, une phrase qui cite un seul add-on
  au singulier, nom d'au moins deux mots (`Reduced the cooldown reduction effect of the Duct Tape
  addon to 3s`, 10.3.2 ; `The Mischief List add-on now…`, 8.6.0 ; `Soma Family Photo Addon +3%
  Haste…`, 8.1.0), rattache le bloc à cet add-on. Seulement pour un changement ou un ajustement
  PTB, jamais un correctif. Écartés : deux add-ons différents dans la phrase, un nom d'un seul mot
  (`the Windstorm addon`, famille de The Wraith), et la tête nue `Nom Add-On`, traitée par la
  marque ci-dessus.
- **Sujet de phrase (`subject`).** Sous la section d'un killer, une phrase qui commence par un
  pouvoir, un add-on ou un objet de ce killer (`Flail can now hit…`, 10.3.2 ; `Night Shroud
  remains active…`, 5.7.0) le prend pour élément. Écartés : sujet entre guillemets (`"Flail"
  changes:`) et sujet joint à un autre (`Half Egg Shell and Cracked Turtle Egg - …`). Une tête qui
  nomme l'add-on (`"Discipline" - Class III:`, `Greased Throttle (was …)`) passe avant cette règle.
- **Élément listé (`listed`).** Sous un libellé d'éléments (`Affected Perks`, 7.6.0), une puce
  sans enfants réduite à un nom du référentiel, de la sorte du libellé, est rattachée à cet
  élément (`Blood Echo`, `Sloppy Butcher`, `Scourge Hook: Gift of Pain`, `Vigil`). Rien n'est
  découvert, sauf l'add-on d'une puce `Nom (Killer)` (règle « Propriétaire entre parenthèses »
  plus bas).
- **Killer seul cité (`mention_single`).** Un changement sans chemin dont toutes les mentions
  désignent un même killer, son pouvoir, ses add-ons ou ses objets prend le chemin [killer], ou
  [killer, élément] si un seul autre élément est cité (`Reverted the Divine Light curve window…`,
  10.1.2a ; `The Nurse can no longer be Lightburned…`, 6.7.0).
  L'ouverture du bloc (première phrase, précédée de la tête si la première ligne n'est qu'un titre
  court) doit citer l'un d'eux : `There is a new settings option in DbD! …` (7.5.0, FOV) ou
  `Hemorrhage Rework` (5.7.0) restent sans chemin. Le killer n'est qu'un contexte, donc pas de
  chemin, dans une section `systemes` ou `maps` (défi d'archive « As The Executioner… »,
  `Doctor's Office` de Treatment Theatre, `Mori System Update`) ou quand l'ouverture parle d'un
  système global (`Bots now know to crouch… The Hag's Phantasm Traps`, 6.6.0). Un survivant ou un
  deuxième killer cité (`Terror Radius`, 8.6.0) laisse aussi le chemin vide. Le bloc rattaché
  prend la catégorie `tueurs` s'il était `autre` (règle des blocs qui ne citent que des killers).
- **Correctifs depuis la PTB.** Un paragraphe `We've done the following fixes since PTB:` (6.7.0)
  et sa liste sont des `ptb-fix`, plus des changements live.

#### Règles de découverte ajoutées après le parseur v5 (noms, rôles, graphies)

`ElementCandidates` (noms), `NoteAnalyzer` (propriétaire et rôle d'un élément découvert),
`ElementCatalog` (graphies voisines, renommages).

- **Famille entre guillemets.** `"Famille" - Variante`, la variante en une à trois majuscules
  initiales, suivie de la fin, de `:`, d'une annotation ou de `add-on`, est un nom entier :
  `"Discipline" - Class III`, `"Order" - Class I`, `"Calm" - Carter's Notes`. Sous un killer, cette
  forme désigne un add-on même hors d'un titre d'add-ons (marque
  `add-on` ou tiret). Le tiret de ce nom n'en fait pas deux mots pour la garde de découverte ;
  ailleurs il joint deux noms (`Dvarka Deepwood - Toba Landing` n'est pas découvert).
- **Guillemets équilibrés.** Des guillemets qui entourent tout le nom sont retirés (`"Philly":` →
  Philly) ; une paire intérieure reste pour la lecture du nom, un guillemet isolé est retiré. Le
  nom enregistré d'un élément découvert perd la paire intérieure (`"Bad Man's" Last Breath` →
  Bad Man's Last Breath, `"Z" Block` → Z Block), sauf celle d'une famille suivie d'un tiret
  (`"Order" - Class I`, add-ons de The Doctor), que les notes écrivent toujours ainsi. Les guillemets ne comptent ni dans la clé ni
  dans la comparaison des noms : aucun alias n'est nécessaire.
- **Propriétaire entre parenthèses (`listed`).** Sous un titre d'add-ons, une puce sans enfants
  `Nom (Killer)` dont la parenthèse résout un killer (`Blind Warrior - White (Wraith)`,
  `Rusted Spike (Deathslinger)`, liste Mangled de 7.6.0) donne le chemin [killer, add-on], les
  deux liens en `listed`, sans état. L'add-on est retrouvé chez ce killer, adopté s'il était sans
  propriétaire, sinon découvert sous le nom entier (`Blind Warrior - White`, pas `Blind
  Warrior`). Une parenthèse qui n'est pas un killer (`(Rare)`) ne nomme rien.
- **Killer en suffixe d'une tête d'add-on.** Sous un titre d'add-ons qui ne nomme aucun killer,
  une tête avec enfants `Nom (Killer):` dont la parenthèse résout un killer du référentiel
  (`Original Pain (The Cenobite):`, 9.3.0 live ; `(Cenobite)` en PTB) donne ce killer pour
  propriétaire à l'add-on : retrouvé chez lui, adopté s'il était découvert sans propriétaire,
  sinon découvert chez lui. Le chemin reste [add-on] (règle `heading`) : le filtre par killer
  passe par le propriétaire, comme `Soma Family Photo (The Singularity)`. Un suffixe qui n'est
  pas un killer (`(Rework)`, `(Alan Wake)` d'un perk) ne donne rien. Mesure (archive, après la
  voie de rattachement) : seuls `addon:original-pain` (propriétaire vide → `killer:the-cenobite`)
  et `Soma Family Photo` (déjà à The Singularity) ont cette forme ; aucun chemin, aucune catégorie
  ne change.
- **Add-ons d'objets de survivant.** Sous un titre d'objets de survivant (`Med-kit Addons`,
  `Toolbox Addons`, `MAP ITEM ADD-ONS`, `KEY ITEM ADD-ONS`, `FOG VIAL ADD-ONS`, `Flashlight
  Add-ons`, `Survivor Item Add-on Updates`), un add-on découvert prend le rôle `survivor`. Si le
  chemin porte un objet de survivant (`item:fog-vial`), cet objet devient son propriétaire. Un
  add-on sans rôle retrouvé plus tard sous un tel titre prend ce rôle ; un add-on `survivor` ne
  passe jamais à un killer. Sans aucun indice (titre d'objet, libellé `Killer`/`Survivor`,
  propriétaire), l'add-on reste sans rôle.
- **Ancien nom en annotation.** Une tête `Nouveau (was Ancien)` ou `Nouveau (was Ancien):`, les
  deux noms en majuscules initiales et l'ancien sans chiffre (`Sharpened Mount (was Chain Mail
  Fragment):`, 8.1.0 ; `High Speed Idler Screw (was Pighouse Gloves)`, 7.5.0), donne l'alias
  `Ancien` sur l'add-on que la tête désigne, daté du patch live précédent comme tout alias relevé.
  Une valeur (`(was 20%)`) ou une rareté (`(was Very Rare)`) n'est pas un ancien nom ; l'annotation
  ne vaut ni pour un perk, ni pour une sous-ligne, ni pour un nom résolu après coup. Juste sous un
  killer, une tête ou un groupe gras ainsi renommé désigne un add-on de ce killer
  (`[b]Counterweight (was Heavy Clutch)[/b]`, 7.5.0). L'élément découvert sous l'ancien nom
  disparaît au profit du nouveau, sauf s'il appartient à un autre killer.
- **Graphie voisine.** Un add-on à découvrir chez un killer qui a déjà, découvert, un add-on à au
  plus deux lettres d'écart (noms d'au moins huit lettres, comparés sans espaces ni ponctuation),
  avec les mêmes numéros (chiffres ou romains), est cet add-on : `Fiz-Spin Soda` → `Fizz-Spin
  Soda`, `Waiting for You to Watch` → `Waiting for You Watch` (7.4.0). `"Order" - Class I` et
  `"Order" - Class II` restent deux add-ons. Le premier découvert garde sa clé et son nom.

#### Règles de portée et de catégorie ajoutées par le parseur v6

`NoteAnalyzer` (découpage, portée des titres, catégorie d'un bloc) et `ElementCatalog` (mentions,
libellés). Précision avant rappel : chaque nouvelle attache a été relue sur toute l'archive (§6.3).

- **Ligne finale au nom d'un autre élément.** Dans un groupe dont la tête résout un élément du
  référentiel, les sous-lignes finales `Nom: …` dont le nom résout un **autre** élément du
  référentiel, **du même type**, deviennent chacune leur bloc, au rang qui suit le groupe
  (`Remember Me: …` sous `[b]Territorial Imperative[/b]`, 7.1.0 live : `perk:remember-me`, règle
  `prefix`). Sinon rien ne bouge : ligne suivie d'une autre ligne (propriétaire incertain), nom
  d'un autre type (`Torment Creek: …` sous `Coldwind Farm`), nom découvert ou inconnu. Effet sur
  l'état (§8.1) : la tête qui ne décrit plus que son élément peut en redonner l'état
  (`Territorial Imperative`, 7.1.0 live). Les rangs suivants de la note se décalent d'un.
- **Killer nommé sans « The » dans un libellé de titre.** À défaut de tout autre élément, un
  libellé de section qui contient la forme courte d'un **seul** killer, chaque mot en majuscule
  initiale, possessif admis, rattache ses blocs à ce killer (règle `section`) : `UX - Singularity's
  Podding and Controlling`, `UX - Knight Guard's Chase` (8.1.0), `Killer - Skull Merchant` (6.6.2).
  Deux killers, ou un mot en minuscule (`spirit`), ne rattachent rien. La règle est réservée aux
  titres : dans le texte, la forme courte (`Unknown`, `Spirit`, `Blight`, `Knight`) est trop
  souvent un mot courant ou un morceau d'un autre nom, et n'est jamais une mention.
- **Un titre de correctifs ferme l'annonce.** Sous une annonce `New …` (règle `section_new`), un
  titre de correctifs (`Bug Fixes`, `Fixes from PTB`) ne reçoit ni l'élément annoncé ni la
  catégorie `nouveau-contenu` : `New Killer: The Slasher > BUG FIXES` (10.0.0 live, zone PTB
  ouverte par `Changes from PTB`) mêle le tutoriel de Meg Thomas, le mori de The First et la tenue de The Oni. À la source ce
  titre est un h3 sous le h2 de l'annonce : la règle tient au libellé, pas au niveau. Les autres
  sous-titres de l'annonce (`NEW KILLER POWER:`, `NEW PERKS:`…) gardent le killer.
- **Objets de survivant : chemin sans killer.** Le premier titre d'objets de survivant retire du
  chemin hérité tout killer et ce qui lui appartient : `Brand New Part` (7.1.0) a pour chemin
  [`addon:brand-new-part`] seul.
- **Map annoncée avec son royaume.** `New Map: Dvarka Deepwood - Toba Landing` (7.0.0, PTB et live)
  : si le nom entier ne résout rien, la seule partie, de part et d'autre du tiret, qui résout une
  map ou un royaume est l'élément annoncé (`realm:toba-landing`, règle `section_new`).
- **Nom en « ! ».** Un nom du référentiel en casse mixte qui finit par `!` ne se cite qu'avec son
  `!` (mentions et libellés) : `Wake Up` sans `!` est l'action de The Nightmare (« the Wake Up
  interaction », 8.5.0 ; « Alarm Clocks/Wake up ») ou un réglage (« Killer Wake Up time », 8.1.0).
  Un nom tout en capitales (`THWACK!`, `ONE-TWO-THREE-FOUR!`) se reconnaît sans. La résolution
  exacte d'une tête (`Wake Up!:`) n'est pas concernée.
- **Catégorie d'un bloc de perk.** Un `change` ou un `ptb-delta` dont le chemin finit sur un perk,
  classé `autre` ou `systemes` par sa section, prend la catégorie `competences` : `Gameplay
  Features` (9.0.0 PTB), `Monstrous Shrine` (6.1.0) et `Scourge Hook: Hangman's Trick` (7.1.0), que
  `shrine` et `hook` font lire comme des systèmes. Jamais pour un bloc `nouveau-contenu`. La
  règle « Nouveauté » de l'API repose sur la règle de nature `section_new` (ajout sous un titre
  « New … ») : la renommer ou la déplacer change les apparitions (`IntroductionRule.SectionNewRule`,
  `AppearanceRuleTests`).

### 6.3 Mesures

**Portée et catégories, parseur v6** (console `ArchiveAnalyzer` hors base, 235 notes de
l'archive, seed courant, avant et après les règles ci-dessus) :

| Mesure | avant | après |
|---|---|---|
| Blocs / `change` | 13 811 / 5 000 | 13 812 / 5 001 (`Remember Me`, 7.1.0 live) |
| Blocs avec chemin | 4 231 | 4 193 |
| Liens `section` / `section_new` / `prefix` | 2 433 / 700 / 476 | 2 435 / 653 / 477 |
| Catégories `nouveau-contenu` / `competences` / `autre` / `systemes` | 320 / 1 531 / 3 279 / 964 | 268 / 1 584 / 3 289 / 954 |
| Mentions | 6 454 | 6 476 |
| États complets | 665 | 666 (`Territorial Imperative`, 7.1.0 live) |
| Rôles, éléments découverts | — | inchangés |

Comparaison bloc à bloc, tout relu. Chemins perdus : les 52 correctifs de `BUG FIXES` (10.0.0
live, rangs 162-213, `ptb-delta`, jamais servis), dont 39 gardent The Slasher en mention ; seule
transition de catégorie qui touche `nouveau-contenu` (52 sortent, aucun n'entre). Chemins
modifiés : `Brand New Part` perd The Onryo ; 5 blocs de `Alarm Clocks/Wake up` (8.5.0 live)
perdent `perk:wake-up`, lu à tort dans le libellé. Chemins gagnés (13, tous justes) : Singularity
et Knight (8.1.0 PTB et live, 6 blocs), Skull Merchant (6.6.2, 2), Toba Landing (7.0.0, 5).
Mentions perdues (15) : 14 `perk:wake-up`, dont une juste (« a few small Tweaks to Wake Up. »,
8.5.0 live, `ptb-delta`) ; `perk:remember-me` passe de mention à chemin dans son propre bloc. Catégories : 52 blocs vers
`competences` (42 `autre`, 10 `systemes`), tous à chemin de perk ; 2 lignes de signature de 8.3.0
(`Until next time…`) suivent leur chemin `Deathbound`, déjà faux avant (limite connue).

**Découverte après le parseur v5** (même console, même archive de 235 notes, même seed, avant et
après les règles de découverte ci-dessus) :

| Mesure | avant | après |
|---|---|---|
| Blocs / `change` | 13 809 / 4 998 | 13 811 / 5 000 (6.7.0 PTB : −6, `Death Engravings` et `Doom Engravings` regroupent leurs lignes ; 7.5.0 PTB et live : +3 chacune, `Misc.` sort du groupe `Filthy Slippers`) |
| Blocs avec chemin | 4 190 | 4 228 |
| Éléments découverts | 333 (add-on 324, objet 9) | 365 (add-on 356, objet 9) |
| Add-ons, objets, perks, pouvoirs découverts sans rôle | 30 clés (101 occurrences) | 0 |
| Propriétaire des add-ons : killer / objet / aucun | 293 / 0 / 31 | 326 / 5 / 25 |
| Alias distincts issus des notes | 22 | 36 (+14 add-ons renommés, 7.5.0 et 8.1.0) |
| Liens par règle `listed` / `mention_single` / `heading` / `prefix` / `subject` | 7 / 109 / 1 363 / 464 / 24 | 99 / 93 / 1 389 / 476 / 20 |
| Dernier lien d'un `change` : add-on / killer | 712 / 1 250 | 786 / 1 216 |
| États complets | 662 | 664 (`Cracked Primer Bulb`, 7.5.0 PTB et live) |
| Mentions | 6 445 | 6 456 |

Comparaison bloc à bloc : 16 blocs perdent une clé, tous relus et justifiés. 5 blocs quittent
`addon:discipline` pour l'add-on précis (`"Discipline" - Class II`, `Class III`, `Carter's Notes`,
7.6.0 et 9.6.1) ; 2 quittent `addon:blind-warrior` (sans propriétaire) pour [The Wraith, `Blind
Warrior - White`] ; 3 quittent `Fiz-Spin Soda` / `Waiting for You to Watch` pour la graphie
canonique ; 6 lignes de 6.7.0 PTB, chacune un bloc rattaché à The Hillbilly, rejoignent le bloc de
leur add-on (`Death Engravings`, `Doom Engravings`, alias de `Clogged Intake` et `Iridescent
Engravings` depuis 7.5.0) : les rangs suivants de cette note se décalent. Mentions perdues :
`addon:discipline` (2 correctifs « any "Discipline" Add-On », une famille), `perk:lightweight`
(2, lu à tort dans `Lightweight Greaves`). Mention gagnée à tort : `Cracked Primer Bulb` dans « The
Cannibal's Speed Limiter Add-on » (7.5.0 live), l'alias `Speed Limiter` de l'add-on de The
Hillbilly ne regardant pas le killer cité. Relecture : les 25 blocs à famille entre guillemets
(10 add-ons de The Doctor), les 46 puces `Nom (Killer)` de 7.6.0 (23 add-ons, PTB et live ;
`Grissly Chains` garde la faute de la note), les 29 add-ons devenus `survivor`, les 14 alias, les
2 fusions et les 7 groupes gras renommés de 7.5.0 : tous justes. Le groupe `[b]Filthy Slippers (was
Iridescent Brick)[/b]` absorbait le libellé gras `[b]Misc.[/b]` qui le suit (score, conseil de
chargement) : un libellé de section en gras ferme désormais le groupe qui le précède (`NoteAnalyzer`,
règle de groupe d'élément), ses 3 blocs restent à The Hillbilly. La garde des numéros écarte les 3 paires `Class I`/`Class II`/`Class III` de The
Doctor, seules autres paires à moins de trois lettres d'écart chez un même killer.

**Parseur v5, rattachement hors tête** (console d'analyse hors base, `ArchiveAnalyzer` sur les 235
notes rattachées de l'archive de prototypage, seed courant de `tools/catalog`, même instantané
avant et après) :

| Mesure | v4 | v5 |
|---|---|---|
| Blocs | 13 779 | 13 799 (têtes `Add-Ons` éclatées : 6.7.0, 7.4.0, 10.1.0) |
| `change` / `ptb-delta` / `ptb-fix` | 4 983 / 992 / 380 | 4 984 / 1 010 / 381 |
| `change` sans chemin | 1 952 | 1 785 |
| Dernier lien killer / add-on / pouvoir / perk | 1 197 / 634 / 114 / 952 | 1 247 / 712 / 145 / 959 |
| Catégories `systemes` / `tueurs` / `evenements-modes` / `maps` | 702 / 1 121 / 159 / 217 | 414 / 1 415 / 143 / 201 |
| Catégories `add-ons` / `nouveau-contenu` / `autre` | 722 / 196 / 502 | 742 / 202 / 503 |
| Liens par règle | — | `section_sibling` 123, `mention_single` 109 (88 blocs), `subject` 24, `sentence` 8, `listed` 7 |
| États complets | 668 | 669 (`Scarlet Egg`, 9.1.0, juste) |
| Add-ons découverts (clés distinctes) | — | +27 (`Scarlet Egg`, `Map of the Realm`, `Mother-Daughter Ring`, `Mischief List`, `Coffee Grounds`…) |

Liens de chemin (note, ligne, élément) : +456, 4 perdus, tous justifiés : les lignes `Add-Ons` /
`Addons:` (6.7.0, 7.4.0, 10.1.0) deviennent des libellés de section, leurs enfants portent un
chemin plus riche. Aucun état perdu ni modifié ; seuls changent le drapeau de tête de
`Scarlet Egg Add-On` et des 15 add-ons de The Judgment (10.1.0). Relecture : les 123 liens
`section_sibling` (tous justes) ; les 53 liens `prefix` gagnés (justes) ; les 24 `subject` et
8 `sentence` (justes ; `Discipline`, `Half Egg Shell and …` et `Windstorm` écartés par les
garde-fous ci-dessus). `mention_single` : les 121 blocs de la première version, tous relus, en
comptaient 3 faux (FOV 7.5.0 PTB et live, `Hemorrhage Rework`) et une quinzaine où le killer n'est
qu'un contexte (bots, défis d'archive, `Doctor's Office`, `Mori System Update`, tenue de concours) ;
les garde-fous d'ouverture, de section et de système global les retirent. Restent 88 blocs, tous
relus : 2 discutables (`Gameplay Changes for The Legion & Ghost Face` réduit à The Legion ; icônes
de tenue de The Huntress, 3.1.1), soit une précision ≥ 97 %. Les 308 blocs passés de `systemes` à
`tueurs` sont des sections `Basekit` / `Base changes` / `… Update` sous un killer. Les notes dont
des blocs sont éclatés (6.7.0, 7.4.0, 10.1.0) voient leurs rangs suivants, donc les identifiants
publics `{gid}-{ordinal}`, décalés.

**Parseur v4** (`NoteParser.CurrentVersion` 3 → 4, rejeu complet requis), archive de 235 notes
rattachées, avec le seed à 540 éléments (§ referentiel.md 6.11) :

| Mesure | avant | v4 |
|---|---|---|
| Éléments découverts | 350 (perk 41, add-on 298, objet 9, killer 1, survivant 1) | 331 (perk 25, add-on 297, objet 9) |
| Add-ons découverts sans propriétaire | 56 | 31 (25 adoptés, tous justes : 19 de The Shape, 6 de The Trickster) |
| Objets au propriétaire killer | 0 | 7 (5 jouets de The Terrifier, Hand/Eye of Vecna) |
| Doublons de forme lâche (`Bloodrush`/`Blood Rush`…) | 8 | 0 |
| Alias distincts issus des notes | 12 | 20 (`Sole Survivor`, `Save the Best for Last`, `Hex: Plaything`…) |
| États complets | 652 | 667 |

Liens de chemin : +134, 4 perdus (la ligne de `Friends 'Til the End`, 7.4.0 live et PTB, quitte
le bloc de The Good Guy pour son propre bloc ; `Surge and Scourge Hook` supprimé). Mentions :
+190 (The Cenobite, The Shape et leurs perks), 22 perdues, devenues des liens de chemin ou
déplacées dans un bloc scindé. Les blocs scindés (7.1.0, 7.4.0, 9.5.0, 9.6.0) décalent les rangs
qui suivent dans ces notes.

**Parseur v3** (`NoteParser.CurrentVersion` 2 → 3), archive de 235 notes rattachées, blocs
`change` des 128 notes live depuis 6.0.1 :

| Mesure | v2 | v3 |
|---|---|---|
| Blocs `change` | 2 456 | 2 371 |
| Sans élément de chemin | 954 (38,8 %) | 854 (36,0 %) |
| Dernier lien : add-on | 174 | 346 |
| Dernier lien : perk | 441 | 470 |
| Dernier lien : killer | 750 | 570 |
| Catégorie `add-ons` finissant sur un add-on | 156 / 386 | 306 / 380 |
| Catégorie `competences` finissant sur un perk | 368 / 440 | 396 / 427 |
| Blocs (toutes notes) finissant sur un add-on | 380 | 708 |
| États complets (dont live) | 531 (273) | 652 (343) |

Aucun triplet (note, ligne, élément) de v2 n'est perdu. Les blocs fusionnés (paragraphe +
liste) font baisser le nombre de blocs : rangs et identifiants publics `{gid}-{ordinal}` changent
après le re-parsing. Restent hors chemin : 7.6.0 `Defaced Smiley Pin (Legion)` et 21 lignes
semblables (add-on suivi d'un surnom de killer, sans enfants), 9.0.2 add-ons en puces texte
`• Nom` suivies d'une ligne sœur, 9.1.0 `Lead Ring (Rework): …` (préfixe texte d'un add-on qui
n'est découvert nulle part avec son killer).

**Prototype** (v0, conservé pour l'historique) :

- Lignes de changement hors correctifs rattachées à au moins un élément : **65,0 %** sur tout le
  corpus (2 753 / 4 236) et **66,7 %** depuis le plancher (2 680 / 4 021). Par règle : hérité
  2 420, propre 306, mention via le gazetteer du corpus 27, aucun 1 483.
- Précision vérifiée à la main sur 30 lignes rattachées, tirées au hasard depuis 2022-06 avec
  les règles finales (graine 7) : **22/30** avec un élément juste comme élément unique. Sur les 8
  erreurs, 6 sont des sous-libellés qui remplacent le propriétaire (`Special Effect: Houndsense`
  au lieu de The Houndmaster, `Innate Skills` au lieu de The Legion, `Cursed Tapes`, `Style
  Points`, `Special-break`, une ligne de perk rattachée à The Unknown). Le chemin d'éléments de
  la règle 4 en corrige 5. Les 2 dernières sont structurelles : un correctif de bots sous `New
  Killer: The Slasher > Bot Improvements`, et le titre `The Archives` pris comme élément (règle 5).
  Un premier tirage, fait avant les règles de titre, donnait 27/30 : il ne vaut plus.
- Sur 20 lignes non rattachées : environ la moitié n'ont pas d'élément de jeu (progression, bots,
  interface, succès) ; les autres sont rattachables avec le référentiel (add-ons « Rusted Spike
  (Deathslinger) », objets « Key », maps « McMillan Estate »).
- Gazetteer amorcé : 82 noms (17 killers, 24 survivants, 41 perks), tirés des sections `New …`.
  Il est trop pauvre et contient du bruit (`Shane Wiigwaas (Released On June 25Th)`). **Le
  référentiel externe est obligatoire** (perks, add-ons, objets, offrandes, maps, avec alias
  datés). Le parseur produit des *candidats* ; la résolution vers un `element_id` passe par le
  référentiel et une table d'alias.

---

## 7. Nature d'un changement

### 7.1 Ce qui n'est pas un changement

Une ligne est un changement si son rôle n'est ni `known_issue`, ni `meta`, ni `ptb_delta`, ni
`ptb_fix`, **et** si elle n'est :
- ni une **note de dev** (`^(dev(eloper)?'?s? note|design note|note from the dev|note\s*:)`, ou
  paragraphe entièrement en italique). Un paragraphe `Note: …` isolé se range sous le bloc qui
  le précède ; sans bloc avant lui, il forme un bloc `meta` (10.3.0 « NOTE: Not all Killers have
  or will have a Power Mori… »). Effet sur l'archive : 2 blocs rattachés au précédent (7.2.3
  live, 8.0.0 PTB : rangs décalés dans ces deux notes), 3 blocs passés en `meta` ;
- ni un **en-tête de groupe** (a des enfants, porte un nom d'élément, et est entièrement en gras
  ou fait au plus 6 mots ou finit par `:`) ;
- ni une **prose d'introduction** (paragraphe sans aucune section au-dessus).

Répartition des lignes des notes live non-stub : bugfix 5 671, change 4 639, ptb_delta 1 015,
ptb_fix 204, known_issue 144, meta 118, sans section 53. Il y a 9 906 lignes de changement au
total.

### 7.2 Règles et précision vérifiée à la main

Tirage aléatoire (graine fixe) sur les lignes de changement des notes live non-stub.
« Précision » : part des lignes pour lesquelles la nature attribuée est juste.

| Règle | Déclencheur | Nature | Lignes | Échantillon vérifié | Précision |
|---|---|---|---|---|---|
| `section_bugfix` | rôle `bugfix` (ancêtre `Bug Fixes`…) | correctif | 5 670 | 20 | **20/20** |
| `fix_verb` | `^(tentatively \|partially \|potentially )?(fixed\|resolved\|corrected)\b` hors section bug | correctif | 46 | 20 | **20/20** |
| `no_longer_bug` | `no longer (crash\|clip\|get stuck\|…)` | correctif | 4 | 4 | 4/4 |
| `section_new` | titre le plus proche `new (killer\|survivor\|map\|…\|perk)`, sans titre `updates\|changes\|tweaks\|adjustments\|from release` entre les deux | ajout | 473 | 20 | **18/20** (erreurs : contenu d'événement sous un titre New Survivor mal emboîté, ligne-en-tête `Wicked`) |
| `section_rework` | titre le plus proche `rework\|updated (killer\|survivor\|map)\|overhaul` | refonte | 206 | 15 | **15/15** |
| `rework` | `^(reworked\|redesigned\|overhauled\|revamped)\b\|(full\|complete) rework\|has been reworked\|\(rework(ed)?\)`, sauf `description\|visual\|vfx\|sfx\|animation` (→ confort) | refonte | 95 | 20 (règles finales, graine 42) | **20/20**. 16 sur 20 sont des suffixes `(Rework)` d'add-ons ou de perks ; l'élément est souvent un groupe (`The Trickster's Add-Ons`) |
| `rename` | `\s[-–]\s.*\bperk \(was [A-Z][^)]*\)$\|name changed to\|\(renamed [^)]+\)\|\brenamed (to\|the)\b` | non classée + signal **alias** ; v4 : aussi ligne entière `Ancien is now Nouveau` (deux noms en majuscules initiales, nouveau nom déjà connu, §6.2) | 13 | 13 | 13/13 (signal de renommage) |
| `removed` | `^(removed\|removes\|retired\|disabled\|deleted)\b` | retrait | 40 | 20 | 18/20 pour « suppression d'un effet ou d'une fonction », **0/20** pour « retrait d'un élément du jeu » |
| `added` | `^(added\|adds)\b` hors bloc d'élément | ajout | 58 | 20 (règles finales) | **11/20** ajout net de contenu ou de fonction (outfits, variations de map, tutoriels, bouton Auto Bloodweb, Abandon) ; 5/20 plutôt confort (retour visuel ou audio, option graphique, support manette) ; 4/20 ajustement d'un système existant (casiers, emblème, anti-triche). Tout le tirage ajoute bien quelque chose. |
| `added_in_element_block` | même verbe dans un bloc de perk/killer | non classée | 45 | (3 du tirage ci-dessus) | c'est un changement d'effet, pas un ajout |
| `revert` | `^revert(ed\|ing)?\b` | non classée | 7 | 7 | 7/7 (sens indéterminable) |
| `qol_verb_in_ui_section` | `^(improved\|updated\|polished\|clarified\|…)` en catégorie interface | confort | 6 | 6 | 4/6 |
| `default` | — | **non classée** | 3 239 | 30 lus | 4 en-têtes non filtrés à ce stade (filtrés depuis), 3 renommages ou `(rework)` (règles ajoutées depuis) |

Répartition finale, toutes notes live non-stub : correctif 5 722, non classée 3 304, ajout 531,
refonte 301, retrait 40, confort 8. Depuis le plancher, hors correctifs : **77,4 % non
classées**.

### 7.3 Buff / nerf : prototype évalué, non retenu

Règle testée : verbe de variation (`^(increased|raised|extended)` / `^(decreased|reduced|lowered|shortened)`)
croisé avec une grandeur de polarité connue (`haste|movement speed|range|radius|tokens|charges|bonus|…`
meilleur à la hausse ; `cooldown|penalty|cast time|charge time|recovery|time to…` meilleur à la
baisse).
- Éligibles : 198 lignes, soit **4,7 %** des changements hors correctifs.
- Précision : **25/30 (83 %)**. Les 5 erreurs ont la même cause : **la grandeur s'applique à
  l'adversaire**. Exemples : rayon de terreur du killer (plus petit = meilleur pour lui),
  pénalité ou Hindered infligés aux survivants par un perk de killer (Gift of Pain, Mastermind),
  portée de vision des survivants pendant la Nightfall de The Dredge.
- **Décision proposée** : pas de buff/nerf automatique. Stocker une `suggestion_nature` à part,
  validée à la main ou par un LLM avec le rôle de l'élément (Q5). La nature affichée reste « non
  classée » tant qu'elle n'est pas validée.

### 7.4 Nature au niveau de l'élément (pour la vue état net)

- `ajout` : seulement à la **première** release live où l'élément apparaît dans une section
  `New …`. Contre-exemple mesuré : `10.3.1` republie `Best Gift Ever` sous `New Survivor Perks:`
  avec une modification `(was …)`. Ce n'est pas un ajout.
- `refonte` : `section_rework`, `rework`, ou titre `Updated Killer: X`.
- `retrait` d'élément : à déduire du référentiel (élément absent de l'état courant) ou d'un
  signal explicite. Les lignes `Removed …` portent sur des effets.
- Les **kill switches** (perks désactivés temporairement, par exemple en prose dans la note
  9.1.1) sont des changements d'état sans balisage dédié. **Proposition** : une détection
  `kill switch|disabled|re-enabled` signalée pour revue.

---

## 8. État d'un élément : texte complet et avant/après

### 8.1 Où trouver le texte complet

- **Nouveau perk** (sections `New … Perks`) : description complète, une ligne ou un sous-arbre par
  effet. C'est l'état initial.
- **Mises à jour de perks 2024+** : le bloc **redonne la description complète** et marque les
  lignes changées. Blocs de perk dans les sections de mise à jour, par année (*tout marqué* /
  *mixte = texte complet + marqueurs* / *aucun marqueur*) : 2022 8/10/26 ; 2023 1/2/23 ;
  2024 32/27/10 ; 2025 62/8/12 ; 2026 22/35/5.
- **2022–2023** : surtout des lignes de delta seules (« Decreased the penalty … (was …) ») ou des
  réécritures complètes préfixées `Reworked:` (6.1.0).
- Lignes des blocs d'élément depuis 2022, hors correctifs : 715 marquées + 389 de contexte dans
  des blocs marqués ; 402 dans des blocs sans aucun marqueur ; 345 dans les sections `New`.

#### Règle de production (`FullTextRules`)

Un bloc de rôle `change` dont l'élément propre est un perk, un pouvoir, un add-on, un objet ou une
offrande enregistre un état complet si ses **lignes source** (lignes de description, hors titre et
notes de dev) passent toutes les gardes et qu'un des cas s'applique.

Lignes source :
- un changement **différé** (`WILL BE IMPLEMENTED IN …`) n'est pas encore l'état : sa ligne et
  les lignes suivantes de même profondeur ou plus sont écartées (10.0.1 Cross-Examination : seule
  la description publiée reste) ;
- le libellé `Reworked:` est retiré (6.1.0 Dark Sense, Spine Chill) ;
- une ligne `… (REMOVED)`, ou une ligne sur la présentation (`The icon has been updated to reflect
  this change`, 9.5.0 Self-Preservation : icône, description ou infobulle mise à jour), compte
  pour la décision mais n'entre pas dans l'état ; `Spine Chill's icon indicates …` décrit un effet
  et reste ; les annotations
  `(was …)`, `(NEW)`, `(Removed …)` et `(Rework)` sont retirées du texte, ainsi qu'une puce texte
  `- ` / `• ` en tête de ligne (8.5.1 Black Box) ;
- sont aussi retirés l'ancien nom `(formerly, “Ultrasonic Trap Speaker”)` (7.3.0) et la
  parenthèse **finale** qui commente le changement (`now`, `change(d)`, `added`, `updated`,
  `adjusted`, `increased`, `decreased`, `reduced`, `from PTB`) : `(adjusted damage source and
  tokens lost)` (7.5.0 Save the Best for Last), `(slightly adjusted functionality)` (7.5.1
  Compound Thirty Three), `(Changed from PTB; …)` (6.6.0 THWACK!,
  Background Player), `(Increased times, added proximity clause)` (7.5.0 Grim Embrace),
  `(now grants the ability to self-heal)` (10.2.0 Road Life), `(No change)` (9.1.1 Potent
  Extract). En milieu de ligne, une parenthèse reste du texte (`Gain a Token (now stacking) …`).
  `(50%, instead of 60%)` porte la valeur courante : elle n'est pas retirée, la garde de journal
  la voit.

Gardes, sur toutes les lignes source :
- **pas de journal de modifications** : aucune ligne (sans annotations) ne commence, telle quelle
  ou après un préfixe `Nom: ` / `Nom - ` (7.3.0 `Supercharge: Increased …`, `Adaptive Lighting:
  Reduced …`), par un verbe de changement (`Increased`, `Reduced`, `Added:`, `Re-added`,
  `Removed`, `Changed`, `Updated`, `Modified` — 5.7.0 PTB Sloppy Butcher, `Modified to account
  for the Hemorrhage Rework` —, `Now`, `No longer`…), par un impératif suivi d'une nouvelle
  valeur (`Increase rarity to Rare`), ni ne remplace une valeur dans le texte (`Haste decreased to
  8%`, `from x2 to x3`, `was 12`, `instead of 60%`), ni ne change un effet en cours de phrase
  (`now lasts|activates|applies|grants|has|is|requires|triggers`, `no longer
  activates|causes|triggers|applies` : 7.7.0 Adrenaline). `Increases …`, `Decrease … by 10%`
  restent des descriptions d'effet. La garde vaut pour tous les cas, annonce et refonte comprises ;
- **un seul élément** : aucune ligne ne nomme un autre élément à état, en préfixe `Nom: …` ou
  seule (7.1.0 Territorial Imperative + `Remember Me: …` ; Clairvoyance + `Breakout`), ni un autre
  élément **du même type** en préfixe `Nom - …` (`Surge - Demogorgon perk` sous un perk). Le type
  compte : `Fog Vial - Whenever you fast-vault…` décrit un effet de Best Gift Ever (10.3.0),
  et `item:fog-vial` est un élément découvert.

Groupe d'élément (§6.2) : un paragraphe à libellé gras (`[b]X[/b] - …`, `[b]X:[/b] …`) qui ne
nomme aucun élément connu ferme le pseudo-titre d'élément qui le précède au lieu d'en hériter.
7.4.0 : `[b]Stranger Things Perks[/b] - now that the Stranger Things DLC…` et sa liste de perks
renommés étaient absorbés par `[b]Made For This[/b]` et servis comme son état. Une note de
développeur en gras (`[b]Dev Note:[/b]`) reste dans le groupe.

Cas :
- **annonce** : section `New …` ou refonte (§7.4) ;
- **mixte** : lignes marquées et lignes de contexte ;
- **entièrement marqué** (format 2024+, sous le seul nom de l'élément) : au moins deux lignes, et
  **pas moins que le dernier état live connu** de l'élément (`ParseContext.LiveStateLengths`,
  états des notes live antérieures). Sans état connu, rien ne distingue une description
  entièrement modifiée d'une liste des seules lignes changées : 8.2.0 Chemical Trap ne garde que
  2 des 4 phrases de sa description. 10.3.0 Dark Arrogance (3 lignes, état 10.2.2 de 3 lignes)
  devient l'état courant ;
- **réécriture sans marqueur** (6.7.0, 7.1.0, sous le seul nom de l'élément) : aucune ligne ne
  parle du changement ou de la description (`now`, `no longer`, `anymore`, `instead of`,
  `description`, `tooltip`, `reverted`, `adjusted`, puce `- `, parenthèse de texte comme
  `(Removed the requirement…)`). 6.7.0 Dead Hard : le paragraphe entier devient l'état.

Mesure sur l'archive (741 annonces, 235 rattachées ; `NoteParser.CurrentVersion` 1 → 2) : blocs
`full_text` 489 → 531, dont 257 → 273 états live.
- Retirés (live) : 28. Journaux de modifications : 6.1.0 Borrowed Time, Calm Spirit, Distortion,
  Iron Will, Lightweight, No One Left Behind, Overzealous, Pop Goes the Weasel, Self-Care ;
  6.1.3 Mettle of Man, Thanatophobia ; 6.2.0 Blast Mine ; 7.3.0 pouvoir de The Skull Merchant
  (refonte mêlée de `Removed …`) ; 7.7.0 Ultimate Weapon ; 8.4.1 Marlinspike ; 9.0.0 Machine
  Learning, Thrilling Tremors ; 9.2.0 Leader, Tenacity ; 9.2.2 Off the Record ; 9.3.0 Styptic
  Agent, Tenacity ; 9.5.0 Better Together, Genetic Limits. Faux add-ons de rareté de 9.5.2
  (`addon:common`, `addon:rare` ×2, `addon:uncommon`, §6.2).
- Modifiés (live) : 18 (libellé `Reworked:`, ligne `(REMOVED)`, annotation `(Removed …)`,
  troncature du différé, point doublé).
- Ajoutés (live) : 44. Réécritures sans marqueur : 34 (6.7.0 ×7 dont Dead Hard, 7.1.0 ×11,
  8.3.0 Bloodrush, 9.1.0 ×14 add-ons de fiole, clé et carte, 9.5.0 Unbreakable) ; entièrement
  marqués : 6 (8.3.0 THWACK!, 8.4.1 Human Greed, 10.2.0 Distressing, Knock Out, 10.3.0 Dark
  Arrogance, Slippery Meat) ; add-ons de The Trickster de 9.5.2 rattachés au bon nom : 4. Tous
  relus : aucun journal de modifications.
- Écartés faute d'état antérieur (entièrement marqués, à documenter par la vue « texte périmé »
  de l'API) : 7.4.0 Iridescent Photo Card, 8.2.0 Chemical Trap, 8.3.0 Dead Man's Switch,
  Distortion, Poised, Predator, 8.4.0 Plunderer's Instinct, 8.5.0 Remember Me, Vigil, 9.2.0
  Monitor and Abuse, 9.5.2 Trick Pouch, 9.6.0 Fast Track, 10.2.0 Bitter Murmur, Dominance,
  Insidious, Kindred, Unrelenting, Whispers.

Mesure des gardes « préfixe de nom, milieu de ligne, même type » et du groupe fermé par un sujet
gras (archive de 741 annonces, 235 rattachées ; console qui exécute le parseur, comparaison par
note et élément, blocs par première ligne) : états 669 → 662 (live 352 → 346), aucun ajouté,
aucun élément découvert ni alias en plus ou en moins ; blocs 13 799 → 13 809 (`change`
4 988 → 4 998, autres rôles inchangés), blocs avec chemin 4 181 → 4 190, aucun chemin perdu ni
modifié.
- Retirés (7, tous relus) : 7.3.0 Supercharge, Adaptive Lighting, Geographical Readout (journal
  derrière `Nom: `), Expired Batteries (`instead of 60%`) ; 7.7.0 Adrenaline live et PTB
  (`now lasts`, `no longer activates`) ; 7.4.0 Made For This (liste des perks Stranger Things
  absorbée ; seule, sa ligne non marquée commentée par `(added Deep Wound condition…)` n'est pas
  une réécriture reconnue, et la phrase sur l'Exhaustion de 7.0.0 n'y figure pas : rien ne prouve
  une description complète ; le bloc 7.4.0 reste rattaché, l'état 7.0.0 est donc périmé au sens
  d'api.md).
- Modifiés (8) : parenthèse finale de changement retirée (6.6.0 THWACK!, Background Player ;
  7.5.0 Grim Embrace live et PTB ; 9.1.1 Potent Extract ; 10.2.0 Road Life live et PTB) et ancien
  nom retiré (7.3.0 Ultrasonic Speaker).
- Blocs ajoutés (10, 7.4.0) : le paragraphe `Stranger Things Perks - …`, sans élément, et ses 9
  perks renommés (`Surge - Demogorgon perk (was Jolt)`…), chacun rattaché à son perk, sans état.
- Restent : 6.7.0 Dead Hard, 10.3.0 Dark Arrogance et Calm Spirit, 10.3.0 et 10.3.1 Best Gift
  Ever ; 30 états conservés tirés au hasard relus, aucun journal.

Mesure des annotations `adjusted`, de la ligne de présentation et du verbe `Modified` (même
console, comparaison bloc à bloc par note et ordinal) : états 666 → 665 (live 349 → 349, PTB
317 → 316), aucun ajouté ; blocs, rôles, chemins, mentions et catégories inchangés (13 812 blocs,
4 193 avec chemin, aucune transition de catégorie).
- Retiré (1, relu) : 5.7.0 PTB Sloppy Butcher, journal `Modified to account for the Hemorrhage
  Rework` suivi d'une valeur remplacée.
- Modifiés (5) : 9.5.0 Self-Preservation live et PTB (ligne sur l'icône retirée), 7.5.0 Save the
  Best for Last live et PTB (`(adjusted damage source and tokens lost)`), 7.5.1 Compound Thirty
  Three (`(slightly adjusted functionality)`).
- Restent : 6.7.0 Dead Hard, 10.3.0 Dark Arrogance et Calm Spirit, 10.3.1 Best Gift Ever,
  10.2.0 This Is Not Happening ; 30 états conservés tirés au hasard relus, aucun journal.

### 8.2 Statut de ligne à stocker

- `delta` : porte `(was …)`, `(previously …)`, `(up/down from …)`, `from X to Y`, `was N`, ou
  `(NEW)` / `(new functionality)` / `(new effect)` / `(added)`. Il y en a 990 avec `was` et 151
  avec `new` hors correctifs.
- `contexte` : sans marqueur, dans un bloc qui en a au moins un. C'est un texte inchangé, à
  afficher grisé.
- `inconnu` : sans marqueur, dans un bloc qui n'en a aucun. On ne sait pas ce qui a changé ;
  tout le bloc est le changement.
- Pour la vue état net : l'état initial d'un perk à la date D est le dernier texte complet
  connu avant D (§8.1, règle de production). L'état final est le dernier texte complet avant la
  fin de l'intervalle.
- **`(was X)` est une annotation, pas l'état « avant » qui fait foi.** Dans les sections
  `ptb_delta`, X est une valeur PTB. Même dans le corps live, X n'est pas toujours la valeur du
  live précédent : en 8.6.0, la PTB dit « Stunning the Killer now awards Survival points (was
  Boldness) » et la note live dit « … now awards Boldness points (was Survival) ». La note live
  compare donc à la PTB, et la valeur live précédente était déjà Boldness. L'avant qui fait foi
  est le dernier texte complet connu de l'élément sur le canal live ; `previous_value` sert à
  l'affichage et au recoupement, signalé s'il contredit cet état.
- Extraire `(was X)` en champ structuré `valeur_precedente` (regex
  `\((?:was|previously|up from|down from)\s+([^)]*)\)`), en gardant le texte d'origine. C'est une
  annotation (voir plus haut).

### 8.3 PTB, notes live et PTB-to-Live

- Note PTB `X.Y.0` contre note live `X.Y.0` : 21 % à 61 % de lignes identiques (10.3.0 : 21 % ;
  9.2.0 : 61 %). Les valeurs du corps live sont les valeurs finales : `Kill Spree` vaut 6/8/10s
  en PTB et 12/16/20s en live ; Xenomorph Tail Attack, 0,35 s en PTB et 0,3 s en live (8.6.0). **La
  note live suffit pour le récap ; les PTB sont exclues par défaut.**
- Sections `ptb_delta` / `ptb_fix` des notes live : rôle à part, exclues du récap et de l'état
  net, sauf les changements live qu'elles portent et que la PTB n'avait pas (§5.6). Elles s'affichent dans le détail du patch, sous « Ajustements depuis la PTB », repliées.
  65 % de leurs valeurs chiffrées se retrouvent dans le corps (132 / 203). Les 35 % restants sont
  surtout des valeurs de pouvoirs et d'add-ons d'un **nouveau** killer, que le corps décrit sans
  chiffres (8.0.0 The Lich, 8.6.0 The Ghoul, 8.2.0 The Dark Lord). Pour la fiche d'un élément
  nouveau, ces lignes complètent l'état initial.
- Annonces `ptb_to_live` : souvent de la prose (« We've increased the detection radius… »), avec
  des `(was …)` relatifs à la PTB. Elles sont redondantes avec la note live et exclues du récap,
  conservées comme source liée au patch.

---

## 9. Prototype et chiffres (`proto_parser.py measure`)

```
items uniques: 741 | notes analysées: 235 (live 159, ptb 62, ptb_to_live 14)
(a) sans perte: lignes 235/235, flux de caractères 235/235
(b) lignes 11 844 (notes live non-stub) | changements 9 906 | avec section 99,9 %
    élément (hors correctifs) 65,0 % (depuis 6.0.1 : 66,7 %)
(c) natures: correctif 5 722, non-classée 3 304, ajout 531, refonte 301, retrait 40, confort 8
    marqueurs delta (hors correctifs): aucun 3 095, was 990, new 151
collisions (version, canal): 1.2.0 live, 2.1.0 ptb, 7.5.0 live (chapitre + hotfix)
```

Cas qui échouent ou restent fragiles :
- prose finale et signature (`MC`) de la note 1.0.2, rangées sous `BUG FIXES` (pas de titre
  pour les isoler) ; c'est avant le plancher ;
- titres mal emboîtés par l'éditeur (10.0.1 `Event` sous `NEW SURVIVOR`, 10.1.0 `Killer perk
  updates` sous `New Survivor: Aurora`) ;
- éléments « groupe » (`The First's Add-Ons`) au lieu de l'add-on précis, quand l'add-on n'est pas
  en préfixe ;
- puces texte `o    ` dans des `[p]` (9.1.1) : elles restent des paragraphes, sans hiérarchie ;
- `Changes from Release` (10.0.1) et changements différés (« WILL BE IMPLEMENTED IN BUGFIX
  PATCH 3 ») ;
- avant 2021, typage chapitre / mid-chapter et noms faux ou absents (table manuelle).

### 9.1 Sortie attendue par ligne (contrat pour l'ingestion .NET)

```
change_line {
  source_note_gid, release_version, release_channel,
  ordinal,                        -- ordre DFS dans la note (stable, rejouable)
  node_kind: item|para,
  depth, parent_ordinal,
  section_path: [label...],       -- libellés d'origine (F9 : section d'origine)
  role: change|bugfix|ptb_delta|ptb_fix|known_issue|meta,
  category, topic,
  nature, nature_rule,            -- règle qui a décidé (audit, rejouable)
  suggestion_nature?,             -- buff/nerf non validé
  line_status: delta|contexte|inconnu,
  previous_value?,                -- contenu de (was …)
  element_path: [{name, rule: own|inherited, granularity}],  -- ordonné : propriétaire puis sous-éléments
  element_mentions: [name],       -- lien faible (correctifs, mentions libres)
  is_devnote, is_header, deferred,
  text                            -- texte d'origine normalisé (espaces), jamais réécrit
}
```
Les notes de dev se rattachent au bloc ou à l'élément qui précède, pour être affichées sous le
changement.

---

## 10. Fixtures (`specs/fixtures/`)

Chaque fichier est l'objet `newsitem` d'origine, champs inchangés, JSON UTF-8.

| Fichier | Titre | Pourquoi |
|---|---|---|
| `10.3.1-live.json` | 10.3.1 \| Bugfix Patch | bugfix 2026 ; `New Survivor Perks` republiés avec `(was …)` (piège pour `ajout`) ; Known Issues |
| `10.3.0-live.json` | 10.3.0 \| Terrifier Patch Notes | chapitre 2026 ; pouvoir en `[p]` multiligne ; blocs de perk mixtes ; `Changes from PTB` ; Known Issues |
| `10.3.0-ptb.json` | 10.3.0 \| Terrifier PTB Patch Notes | PTB à comparer avec la note live |
| `10.3.0-ptb_to_live.json` | PTB-to-Live Update \| The Terrifier | delta PTB→live sans version, en prose |
| `10.2.0-live.json` | 10.2.0 \| Mid-Chapter | mid-chapter, 466 lignes, nombreuses mises à jour de perks |
| `10.2.2a-live.json` | 10.2.2a Backend Bugfix Patch | backend (Backend Tunables), `(was …)` en italique, sans titre de section |
| `5.1.0-live.json` | RELEASE INFORMATION & PATCH NOTES \| 5.1.0 | 2021 : planning + notes, `[h1]`/`[h2]`, `Changes from PTB to Live:` |
| `7.0.0-live.json` | 7.0.0 \| End Transmission | 2023 : section `Public Test Build (PTB) Adjustments` |
| `1.0.2-live.json` | Dead by Daylight patch 1.0.2 is now live! | plus ancienne note complète : texte brut, titres en capitales, signature |
| `10.0.1-live.json` | 10.0.1 | atypique : titre nu, `NEW SURVIVOR` en h2, changement différé « BUGFIX PATCH 3 », italique imbriqué, image du CDN de l'ancien forum |
| `10.0.0-live.json` | 10.0.0 \| Jason Patch Notes | `Changes from PTB` vide suivi d'un h2 frère `New Killer: The Slasher` (zone PTB, §5.5) |
| `9.6.0-live.json` | 9.6.0 \| Patch Notes | second `Bug Fixes` après `Changes from PTB` (§5.5) |
| `9.5.0-live.json` | 9.5.0 \| All-Kill: Comeback | `Feature Updates` et second `Bug Fixes` après `Changes from PTB` (§5.5) ; changements live dans la zone PTB (§5.6) |
| `9.5.0-ptb.json` | 9.5.0 \| PTB Patch Notes | PTB de même version : ne change ni The Ghost Face, ni Low Profile, ni l'add-on Soot de The Wraith (§5.6) |
| `6.7.0-live.json` | 6.7.0 \| Mid-Chapter | témoin : seul `Bug Fixes` après `Changes from PTB to Live`, reste live ; perks réécrits sans marqueur (Dead Hard, §8.1) |
| `10.0.3-live.json` | 10.0.3 \| Bugfix Patch | `Cross-Examination` en tête nue sous `New Survivor Perks`, déjà ajouté en 10.0.1 (`section_new_repeat`, §6.2) |
| `8.6.0-live.json` | 8.6.0 \| Tokyo Ghoul | killers cités hors section (`Terror Radius`), add-on nommé dans sa phrase, introduction `including:` + liste |
| `8.1.0-live.json` | 8.1.0 \| Tomb Raider | `Autodidact:` paragraphe séparé de sa liste ; 12 perks et add-ons de The Knight (§4.2, §6.2) |
| `7.6.0-live.json` | Update 7.6.0 \| All Things Wicked | nouveaux perks en têtes nues sous `New Killer` / `New Survivor` (chemin `[killer, perk]`) |

**Tests proposés** : sans perte (les deux oracles) sur chaque fixture ; arbre de référence
figé (snapshot du `dump`) ; assertions ciblées. Exemples :
- 10.3.1 ne produit aucun `ajout` **au niveau élément**. Best Gift Ever a déjà été ajouté en
  10.3.0 (règle du §7.4). Le prototype, qui n'a pas d'historique, le marque encore `section_new`
  au niveau ligne.
- Dans 10.3.0, les lignes sous `Changes from PTB` ont le rôle `ptb_delta`. Les 2 lignes de
  `Calm Spirit` ont les statuts `contexte`, puis `delta` avec `previous_value = "8/9/10%"`.
- 7.0.0 contient 20 lignes `ptb_delta`.

---

## 11. Décisions à prendre

1. Profondeur historique (Q4) : plancher `6.0.1` sur Steam seul, ou complément Wayback pour
   2016–2022 (au moins 53 versions sans note complète).
2. Les lignes `ptb_delta` d'un **nouveau** contenu complètent-elles l'état initial sur la fiche
   d'élément ? Proposition : oui, marquées « ajusté avant la sortie ».
3. Buff/nerf : validation manuelle ou LLM (Q5) à partir de `suggestion_nature`, jamais affichée
   sans validation.
4. Libellés génériques de section → `autre` (recommandé) plutôt que `systemes`.
5. Kill switches et réactivations (« has been re-enabled ») : nature dédiée, ou `non classée` avec
   une étiquette ?
6. Re-parsing : le parseur est déterministe et versionné (`parser_version` sur chaque ligne).
   Toute évolution des règles rejoue l'archive brute (exigence du cadrage).
