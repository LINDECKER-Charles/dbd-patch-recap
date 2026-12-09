# 0011 — Une icône pour tout : image représentative, sinon pictogramme maison

## Contexte

Les entrées de la galerie de filtres et des cartes sans image affichaient deux initiales dans
la forme de leur famille (ADR 0007). Sur tout le corpus couvert, 405 des quelque 800 facettes
n'avaient pas d'image : 333 add-ons, 9 objets, 18 maps, 39 compétences, 3 tueurs, 1 survivant
et 2 pouvoirs. Le fonds `dbd-assets` ne contient aucune icône d'add-on, d'objet ni d'offrande,
ni de vue par map : le site officiel ne les publie pas, et les sites qui les ont sont écartés du
fonds. En staging et en production, toutes les images valent `null` tant que Q10 reste ouverte.

L'interface doit montrer une icône pour chaque élément et pour chaque choix d'un filtre.

## Décision

- **Règle Icône** (back, `ElementIconRule`, docs/api.md) : `ElementRef.icon` est l'image propre de
  l'élément, sinon l'image que le fonds tient pour lui. Un add-on ou un objet de tueur prend
  l'icône du pouvoir de ce tueur, à défaut son portrait ; une map prend la première vue de son
  royaume. Le key art d'un chapitre n'est pas emprunté : la charte le réserve à la chronologie
  et à la fiche patch.
- **Image prêtée** (front) : un add-on ou un objet montre son image dans la forme de sa famille
  (biseau), pour ne pas passer pour le pouvoir lui-même.
- **Pictogrammes maison** : sans image, ou en cas d'échec de chargement, la forme de la famille
  porte un pictogramme original, au trait, au lieu des initiales. Le même jeu sert aux puces des
  filtres (nature, catégorie, type de patch) et au sélecteur de rôle. Les tracés sont versionnés
  dans le front (`shared/ui/picto/picto-paths.ts`) et documentés par la charte (Pictogramme).

## Conséquences

- Aucun visuel de Behaviour n'entre dans le dépôt : les pictogrammes sont des tracés originaux.
  Ils sont donc servis partout, et l'interface de production est complète sous Q10.
- 285 des 342 add-ons et objets de la période couverte empruntent l'icône d'un pouvoir. Les
  autres (add-ons de survivant, add-ons dont le tueur n'a pas d'image) gardent le pictogramme
  de leur famille, comme les offrandes, les compétences générales et les personnages sous licence.
- Trancher Q10 ne change pas la règle : seules les images du fonds apparaissent ou disparaissent.
  Tranchée par l'ADR 0016 : elles apparaissent partout.
- Une vraie icône d'add-on ou d'objet suppose d'abord une source admise dans le fonds et une
  entrée au référentiel : la règle la préférera alors d'elle-même à l'image prêtée.
- Complétée par l'ADR 0013 : les personnages sous licence ont leurs visuels officiels, et les
  icônes extraites du jeu passent avant l'image prêtée. Le cadre ne se décide plus d'après la
  famille mais d'après `ImageRef.framed`.
