# 0006 — État net fondé sur les seuls textes complets

## Contexte

La vue état net montre l'état d'un élément au début et à la fin de l'intervalle. Les
annotations `(was X)` ne sont pas fiables comme état antérieur : en 8.6.0, la note live compare
à la PTB, pas au live précédent.

## Décision

- Un bloc qui redonne la description entière d'un élément (ajout, refonte, bloc mixte de lignes
  marquées et de contexte) enregistre un état complet de l'élément à cette version.
- Avant : dernier état complet publié avant le début de l'intervalle. Après : état à la fin de
  l'intervalle, soit le dernier état complet publié jusqu'à sa fin incluse (même règle que l'état
  courant, bornée à `to`). Diff mot à mot côté serveur.
- Sans état connu : une raison (« Aucun texte complet publié avant la période »…), jamais de
  reconstruction.

## Conséquences

- L'avant/après est disponible surtout pour les compétences depuis 2024 ; ailleurs, la vue
  montre la chaîne des étapes seule.

## Amendement (décembre 2026) : production et péremption du texte complet

La décision initiale (« un bloc qui redonne la description entière ») laissait passer des journaux
de modifications et des listes de seules lignes changées, qui donnaient un faux état. Règle de
production (`FullTextRules`, détail dans [parseur-steam.md](../ingestion/parseur-steam.md) §8.1) :
un bloc `change` dont l'élément propre est un perk, un pouvoir, un add-on, un objet ou une offrande
enregistre un état si ses lignes source passent toutes les gardes, puis dans l'un des cas ci-dessous.

- Lignes source : un changement **différé** (`WILL BE IMPLEMENTED IN …`) et ce qui le suit au même
  niveau sont écartés (troncature différée) ; `Reworked:` et les annotations `(was …)`, `(NEW)`
  sont retirés du texte.
- Garde **journal de modifications** : aucune ligne ne commence par un verbe de changement
  (`Increased`, `Removed`, `Now`…) ni ne remplace une valeur dans le texte.
- Garde **élément unique** : aucune ligne ne nomme un autre élément à état.
- Cas : annonce (`New …`, refonte) ; mixte (lignes marquées et de contexte) ; **bloc entièrement
  marqué** (2024+) d'au moins deux lignes et pas plus court que le dernier état live connu (sans
  état antérieur, rien ne le distingue d'une liste de lignes changées) ; **réécriture non marquée**
  sous le seul nom de l'élément, si aucune ligne ne parle du changement.

Côté lecture, un texte complet n'est plus valable indéfiniment. Il est **périmé** si un bloc
`change` live, non différé, dont l'élément cible (dernier du chemin) est cet élément, est publié
dans un patch postérieur à celui du texte, dans la même fenêtre ; seul le dernier texte de la
fenêtre est évalué. Un changement d'add-on ne périme donc pas le texte de son tueur. L'absence
d'état se dit désormais par une raison, jamais par un silence : `introduced` (l'élément n'existait
pas avant l'intervalle), `undocumented` (aucun texte complet publié de ce côté de l'intervalle), `outdated` (dernier texte
dépassé par des changements partiels) ; avec `includePtb`, `introduced` peut venir de la première
apparition PTB de l'intervalle. Contrat : [api.md](../api.md), « Raisons d'absence ».

L'apparition, live comme PTB, suit la règle Nouveauté du récap ([api.md](../api.md)) : premier patch
du canal qui rattache l'élément par son chemin, s'il l'y porte dans un ajout placé sous un titre
« New … » (règle d'ingestion `section_new`). Un ajout décidé sur le seul verbe de la ligne
(« Added new chase music to The Ghost Face. ») ne date l'apparition de personne : sans cette garde,
`introduced` aurait remplacé `undocumented` pour des éléments plus anciens que l'archive (The Ghost
Face en 5.7.2, The Blight en 4.7.1, Haddie Kaur en 6.6.0 et 6.6.0 PTB, Down to the Last en 6.1.0
et 6.1.0 PTB). Seule perte mesurée, avant le plancher : The Trickster, annoncé « Added a new
Killer » sous « FEATURES » en 4.6.0 PTB.

Trade-off : on préfère ne rien afficher qu'un état possiblement faux. Les gardes retirent 28 faux
états live de l'archive (journaux de modifications) ; les cas « entièrement marqué » et « réécriture
non marquée » en récupèrent d'autres (blocs `full_text` 489 → 531).
