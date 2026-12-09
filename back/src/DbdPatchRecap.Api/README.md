# DbdPatchRecap.Api

API HTTP en lecture seule. Le contrat (champs, énumérations, codes d'erreur) est
[docs/api.md](../../../docs/api.md) ; ce document décrit l'implémentation.

## Points d'accès

| Route | Tranche | Notes |
|---|---|---|
| `GET /api/meta` | `Features/Meta` | `lastIngestion` : dernière exécution terminée, toutes sortes confondues |
| `GET /api/patches?includePtb=` | `Features/Patches` | Du plus récent au plus ancien |
| `GET /api/patches/{id}` | `Features/Patches` | Sections : blocs consécutifs d'une même section, notes dans l'ordre principale, hotfix, PTB-to-Live |
| `GET /api/patches/{id}/bugfixes` | `Features/Patches` | Correctifs d'un patch, chargés quand le groupe du récap se déplie ; hors annonces PTB-to-Live |
| `GET /api/recap` | `Features/Recap` | Règles F1/F2 ; regroupement pur dans `RecapAssembler` ; correctifs résumés (comptes, thèmes, éléments) ; facettes (`RecapFacets`) |
| `GET /api/elements?kind=` | `Features/Elements` | Triés par nom |
| `GET /api/elements/{kind}/{slug}` | `Features/Elements` | Ancien slug : `301` vers le slug courant |
| `GET /api/elements/{kind}/{slug}/net` | `Features/Elements` | Diff mot à mot pur dans `WordDiff` ; `includePtb` n'ajoute que des étapes ; ancien slug : `301`, requête conservée |
| `GET /api/search?q=&limit=` | `Features/Search` | `q` compté en points de code, caractères de contrôle refusés ; `limit` de 1 à 50 (20 par défaut) |

Toutes les routes répondent en `GET` et `HEAD` (`MapRead`) et passent par la limitation par
adresse de `/api`.

## Lecture

- `Features/Shared/ReferenceData` : patchs (résumés compris) et éléments, chargés en quatre requêtes
  une fois par version des données, partagés par toutes les requêtes. Toute `PatchRef` et toute
  `ElementRef` en viennent : aucune requête par élément.
- `BlockReader` : blocs complets en trois requêtes (blocs avec section et note, lignes,
  rattachements), le filtre étant rejoué en sous-requête. Projections `AsNoTracking`.
- `BlockQueries.Eligible` : révisions courantes des notes, hors annonces PTB-to-Live (ADR 0005).
  Base du récap, de l'état net, de la fiche et des comptes des résumés de patch.
- Récap sur deux ans (52 patchs, 7 800 blocs), mesuré par `RecapPerformanceTests` sur un poste de
  développement : environ 0,4 s sans cache, 0,1 s en cache, 0,55 à 1,35 s pour le premier appel après
  démarrage (compilation des requêtes EF et chargement des données de référence).
- **Correctifs à la demande** : le récap ne porte plus que leurs comptes par patch, par thème et par
  élément (une requête : thème et éléments rattachés de chaque correctif, sans ses lignes), les blocs se
  chargent par patch. Sur l'archive réelle, `/api/recap?from=2024-12-01`
  pesait 4 102 587 octets bruts (1 083 112 en Brotli), dont 59,9 % de blocs de correctifs (2 742
  blocs, 45 patchs). Estimation tirée de cette réponse (blocs de correctifs remplacés par leurs
  résumés de 12 Ko, `categories` et `newElements` ajoutés) : environ 1 696 519 octets bruts (−58,6 %).
- **Facettes et éléments des correctifs** : calculés sur les blocs déjà lus et les références de
  `ReferenceData` (`ElementByKey` pour les propriétaires), sans requête par élément. Sur le jeu de
  `RecapPerformanceTests` (600 perks), la réponse passe de 8 457 262 à 8 608 183 octets bruts
  (+150 921, +1,8 %), sans écart de temps mesurable (à froid 1,1 s, sans cache 0,26 à 0,29 s, en cache
  0,05 à 0,08 s). Sur la base locale, un récap depuis le 2024-12-01 compterait environ 450 facettes (estimation
  SQL, annonces PTB-to-Live non exclues).

## Cache

- **HTTP** (`Common/Caching/ConditionalReadFilter`) : `ETag` faible `W/"{version}-{empreinte}"` (la
  compression change les octets, pas le contenu ; `If-None-Match` se compare faiblement), la version
  étant celle des données (`IDataVersionReader` : dernière exécution d'ingestion qui a modifié la base),
  l'empreinte couvrant le build déployé (version complète et `Observability:Version`), `Media:Enabled`
  et, selon la route, la date du jour (fin d'intervalle par défaut) ou la dernière exécution
  (`/api/meta`). `Cache-Control: public, no-cache` ;
  `304` sur `If-None-Match`. Le gestionnaire s'exécute d'abord : seule une réponse `200` est étiquetée.
- **Mémoire** : données de référence de la dernière version dans un emplacement unique
  (`ReferenceDataSource`, un chargement par version) ; contenu du récap par (version, liste des patchs
  couverts) dans `ReadCache`, borné en taille : deux bornes qui couvrent les mêmes patchs partagent une
  entrée. Un seul calcul par clé (`GetOrCreateAsync`), dans sa propre portée et sans le jeton de la
  requête : l'abandon du premier demandeur n'interrompt pas les autres ; un échec n'est pas retenu.
  Une ingestion change la version : les entrées précédentes ne sont plus lues et expirent.

## Règles dérivées

Ce que le schéma ne porte pas et que l'API déduit :

- **Nouveauté** (`isNew`, `newElements`, `introducedIn`, `PatchSummary.newContent` ; `IntroductionRule`) :
  premier patch d'un canal qui rattache l'élément par son chemin, s'il l'y porte à n'importe quelle place
  d'un bloc d'apparition, soit un `change` de nature `addition` posée par la règle d'ingestion
  `section_new` (titre « New … »). Un ajout décidé sur le seul verbe de la ligne (« Added … ») n'en est
  pas un. `ReferenceDataLoader` la calcule une fois par version des données (`LiveAppearance`,
  `PtbAppearance`) ; récap et état net la relisent sur leurs blocs. Dépendance envers l'ingestion :
  la valeur `section_new` de `change_blocks.nature_rules` (`IntroductionRule.SectionNewRule`, copie de
  la constante interne de l'ingestion, liée par `AppearanceRuleTests` de bout en bout).
- **Perks touchées** (`totals.perks`) : facettes perk dont le compte de changements est non nul, le
  nombre de la rangée « Compétences » de la galerie, mentions d'un `change` sans élément comprises.
- **Rôle d'un item** : rôle de l'élément, à défaut celui de son propriétaire, à défaut celui du titre
  de section le plus proche (`SectionRoleRule`).
- **Catégorie d'un item** hors nouveauté : d'après le type d'élément (un objet qui appartient à un
  tueur, comme les jouets de The Terrifier, va avec les tueurs), sinon la plus fréquente de ses
  blocs hors `new-content` (la plus récente à égalité, `other` à défaut). `categories` : celle de
  l'item et celles des blocs, `new-content` seulement pour un item nouveau.
- **Texte périmé** (`StateTimeline`) : un texte complet ne vaut plus dès qu'un bloc `change` live, non
  différé, dont l'élément est la cible, paraît dans un patch postérieur de la même fenêtre (avant
  l'intervalle, dans l'intervalle, ou toute la base pour `currentState`). Le dernier texte de la fenêtre
  décide seul ; la raison d'absence est `introduced`, `outdated` ou `undocumented`.
- **Thème d'un correctif** : `topic`, à défaut `category` (`BugfixTally`, commun au résumé et au groupe).
  Base de `BugfixSummary.categories` (un thème par bloc, ordre de la note) et de `topics` (leur décompte).
- **Éléments d'un bloc pour les filtres** (`BugfixTally.ElementKeys`) : clés des éléments cités (chemin
  et mentions d'un correctif, cible d'un changement) et de leurs propriétaires, chacune une fois. Base
  de `BugfixSummary.keys` et des comptes des facettes, recalculable par le front depuis les blocs de
  `/api/patches/{id}/bugfixes`.
- **Facettes** (`RecapFacets`) : éléments des huit types filtrables dont un compte est non nul, avec leur
  `ElementRef` complète tirée de `ReferenceData` (un propriétaire n'est cité dans les blocs que par un
  résumé sans icône) ; tri par type puis nom normalisé (`NameNormalizer`, sans accents ni casse) sans
  « the » initial, puis clé. Un royaume (propriétaire d'une map) n'en est pas une.
- **Historique d'une fiche** : blocs qui rattachent l'élément à n'importe quelle place de leur chemin,
  tous canaux ; l'état net et le récap ne prennent que l'élément le plus précis.
- **Ancien slug** : slug courant dont la part tirée du nom (règle `ElementCatalog.Slug` du référentiel)
  est remplacée par celle de l'ancien nom, préfixe de royaume ou suffixe de propriétaire conservé ;
  type et slug insensibles à la casse.
- **Extrait de recherche** : `ts_headline` sur les lignes du bloc, sans la ligne de tête quand elle ne
  fait que nommer l'élément cible.
- **`SourceRef.online`** : vrai si la note a une URL (aucune vérification de disponibilité n'est stockée).
- **`coverage.floorDate`** : date de la note live du plancher, à défaut de la première version live
  qui le suit ; `null` sur une base vide.
- **Images** : `width`/`height` à `null` (le référentiel ne les donne pas) ; icône d'un personnage :
  son portrait.

## Tests

`tests/DbdPatchRecap.Api.Tests` : `Unit/` (regroupement, nouveauté, texte périmé, cache, diff, extraits,
règles), `Integration/Read/`
sur un jeu de données inséré par `RecapDataset` (PostgreSQL Testcontainers).
