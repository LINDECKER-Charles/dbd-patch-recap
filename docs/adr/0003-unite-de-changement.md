# 0003 — Le bloc d'élément est l'unité de changement

## Contexte

Depuis 2024, une mise à jour de compétence redonne sa description complète et marque les seules
lignes modifiées (`(was …)`, `(NEW)`). Une ligne isolée n'a donc pas de sens sans son bloc. Un
add-on se lit sous son tueur : l'élément d'une ligne est un chemin, pas un nom unique.

## Décision

- Unité : le **bloc** (une entrée de liste de premier niveau d'une section et ses sous-lignes,
  ou un paragraphe isolé). Chaque ligne garde un statut `delta`, `context` ou `unknown`.
- Rattachement : `elementPath` ordonné, propriétaire puis sous-élément ; les citations libres
  (correctifs) sont des `mentions`, sans valeur structurelle.
- Récap : un élément (le plus précis du chemin) donne une carte ; chaque patch qui le touche donne
  une étape.

## Conséquences

- Test sans perte : chaque ligne feuille d'une note se retrouve exactement une fois dans les blocs.
- Le référentiel d'éléments est indispensable : la structure seule rattache deux tiers des lignes.

## Amendement (décembre 2026) : paragraphe d'introduction et sa liste

Un paragraphe de premier niveau immédiatement suivi d'une liste forme **un seul bloc** (lignes de
profondeur 0 puis 1) lorsqu'il nomme un élément, ou lorsqu'il finit par `:` et qu'aucun item de la
liste ne nomme un élément ni n'a d'enfants (8.1.0 `Autodidact:` + liste, 8.6.0 `… retain some
progress including:` + `Bloodpoints`, `Match XP`). Sinon il redevient une ligne et ses items
reprennent leur bloc propre (`The following perks were changed:` + `Iron Will: …`). Auparavant le
paragraphe et chaque item donnaient des blocs séparés, et le texte d'introduction se perdait loin
de ce qu'il annonçait.

Conséquence : les ordinaux de bloc, donc les identifiants publics `{gid}-{ordinal}`, se décalent
dans les notes concernées (2 456 → 2 371 blocs `change` live) ; tout lien conservé vers un ancien
identifiant est périmé. Règle détaillée : [parseur-steam.md](../ingestion/parseur-steam.md) §4.2 et
§6.2. Le test sans perte reste valable : chaque ligne feuille se retrouve exactement une fois.
