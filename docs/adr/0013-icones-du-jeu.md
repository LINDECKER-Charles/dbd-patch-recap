# 0013 — Vraies icônes : fiches officielles archivées et icônes extraites du jeu

## Contexte

L'ADR 0011 donne une icône à tout, mais souvent d'emprunt ou un pictogramme. Les vraies icônes
manquaient pour deux raisons :

- Les personnages sous licence (The Shape, The Cenobite, The Good Guy, Laurie Strode) ont quitté
  le site officiel. Leurs 4 portraits, 3 pouvoirs et 12 perks n'étaient pas dans le fonds.
- Le site officiel n'a jamais publié les perks générales (27), les add-ons, les objets ni les
  offrandes. Les sites qui les ont (deadbydaylight.wiki.gg, nightlight.gg, dbd-info.com) sont
  écartés du fonds : leur `robots.txt` interdit nommément les agents Claude. Fandom et
  dbd.tricky.lol refusent l'accès automatisé.

L'utilisateur exige une vraie icône pour tout ce qui n'est pas un concept (décision du
9 décembre 2026).

## Décision

- **Personnages sous licence** : leur dernière fiche `page-data` archivée par la Wayback Machine
  (web.archive.org, sans `robots.txt`) donne les visuels officiels. Ces visuels viennent du CDN
  officiel `assets.deadbydaylight.com`, toujours en ligne. Ils sont rangés comme le tri du fonds
  (`03-personnages`, `04-perks`, `05-pouvoirs`) et portés par les `additions` de
  `tools/catalog/overrides.json` (`media`). Une perk renommée à la fin de sa licence garde l'icône
  officielle d'avant son renommage (*Keep Them Waiting* montre *Save the Best for Last*).
- **Icônes du jeu** : le dépôt public `IIInitiationnn/BloodEmporium` est admis comme source, à un
  commit figé. Il tient les icônes extraites des fichiers du jeu et la base nom ↔ fichier
  (`assets/data.db`). C'est une exception, voulue par l'utilisateur, à la règle « sites de
  Behaviour seulement » du fonds. Le dépôt n'a pas de licence ; les icônes restent la propriété de
  Behaviour. Elles sont copiées telles quelles sous `20-icones-jeu/<catégorie>/`, un dossier à part
  qu'on peut retirer d'un bloc. Le contenu jamais sorti (catégorie `unused`) reste au fonds mais
  n'entre pas dans l'index.
- Les deux sources passent par `dbd-assets/scripts/dbd_complements.py`, qui écrit
  `index/complements.jsonl` (provenance, SHA-256). `tools/catalog/build_icon_index.py` en tire
  `tools/catalog/icons.seed.json` : chemins seulement, embarqué dans l'API.
- **Règle Icône** (`ElementIconRule`, docs/api.md) : après l'image propre de l'élément, une perk,
  un add-on, un objet ou une offrande prend son icône du jeu (`GameIconIndex`). L'appariement se
  fait par type et par nom de même forme lâche, sinon, hors perks, par graphie voisine
  (« Moldy Electrode » / « Mouldy Electrode »). Il reste dans le périmètre du tueur : jamais l'icône
  d'un autre tueur. Si plusieurs fichiers conviennent, l'élément n'a pas d'icône du jeu, et l'image
  prêtée de l'ADR 0011 prend le relais.
- **`ImageRef.framed`** : un glyphe du jeu est blanc, sans le cadre que le site officiel compose.
  L'API le marque `framed`, comme une image prêtée, et le front le pose dans la forme de la famille
  (losange d'une compétence, biseau d'un add-on, rond d'une offrande). Le front ne décide plus du
  cadre d'après le type de l'élément.

## Conséquences

- Mesure sur la base de développement du 9 décembre 2026 : les 27 perks générales ont leur icône
  du jeu, et 346 add-ons sur 357 aussi. Les visuels des 19 éléments sous licence n'arrivent en base
  qu'au `seed-catalog` suivant. Restent en image prêtée ou en pictogramme 11 add-ons absents du
  dépôt ou renommés (*Ultrasonic Speaker*, *Chili*…), les objets de pouvoir (*Hand of Vecna*,
  jouets de The Terrifier), *Fog Vial* et *Invoking Salt*.
- Aucun visuel n'entre dans le dépôt de l'application : seuls des chemins relatifs au fonds.
  Sous Q10, staging et production restaient sans image (ADR 0007) ; l'ADR 0016 les sert partout,
  en copies dérivées sous `media/`.
- Mettre à jour les icônes du jeu, c'est changer le commit figé de `dbd_complements.py`, relancer
  le script puis `build_icon_index.py`. Une nouvelle catégorie de tueur inconnue du référentiel
  arrête le générateur.
- Les noms du dépôt ne font pas foi : il nomme *Toy With Them* la perk que les notes Steam
  appellent *Keep Them Waiting*. Le référentiel reste la source des noms, et l'index ne sert
  qu'aux icônes.
