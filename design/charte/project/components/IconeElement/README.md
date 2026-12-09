# IconeElement

Montre l'élément concerné par un changement : icône de compétence ou de pouvoir, portrait de personnage, image prêtée par le propriétaire, ou pictogramme de la famille. **Il y a toujours une icône** (ADR 0011).

**Le consommateur fournit** : la famille de l'élément, l'URL de son image si l'API en donne une (règle Icône de `docs/api.md`), son nom (texte alternatif du contexte).

- Compétences : les icônes du site sont déjà en losange avec leur fond. Les afficher telles quelles, `object-fit: contain`, à 56 px dans une carte de changement et 64 px en grille. La couleur de fond varie selon le lot d'export (orange, violet, vert, sans fond) et **ne veut rien dire** : ne jamais la lire comme une rareté.
- Pouvoirs : icône carrée telle quelle.
- Portraits : carré, `object-fit: cover` ; le fond rouge (tueur) ou bleu (survivant) est dans l'image.
- Maps et royaumes : première vue du royaume, recadrée au carré (`pr-icone--vue`, `object-fit: cover`). Un chapitre garde son pictogramme : le key art reste à la chronologie et à la fiche patch.
- Icône du jeu (ADR 0013) : compétence générale, add-on, objet ou offrande sans icône du site. C'est un glyphe blanc sans cadre, que l'API marque `framed` : il se pose dans la forme de la famille (`pr-vide pr-vide--competence`, `--addon`, `--objet` ou `--offrande`, fond `surface-haute`, image `pr-vide__image`). Il occupe 76 % de la forme, 70 % dans le losange, dont il doit tenir dans le cercle inscrit.
- Image prêtée : un add-on ou un objet de tueur sans icône du jeu emprunte l'icône du pouvoir de son tueur, elle aussi marquée `framed` et posée à 76 % dans la forme de sa famille : la forme dit « add-on de ce pouvoir », pas « ce pouvoir ». Le cadre suit toujours `framed`, jamais la seule famille : une image non marquée s'affiche seule.
- Sans image (quelques add-ons et objets de pouvoir absents des deux sources, tout en staging et en production sous Q10) ou en cas d'échec de chargement : le pictogramme maison de la famille (composant Pictogramme) en `texte-doux`, à 50 % de la forme (40 % dans le losange), trait 2 px. Formes : compétence `losange` ; add-on et objet `biseau` ; offrande `rayon-rond` ; personnage, pouvoir et neutres carré. Une image en échec n'est jamais retentée. Ne pas aller chercher les images manquantes sur les sites écartés du fonds.
- Sélection dans une grille : contour 2 px `rouge` décalé de 2 px, plus `lueur-rouge` (classe `pr-icone--choisie`). La lueur seule ne suffit pas.
- L'icône est décorative quand le nom est écrit à côté (`alt=""`, `aria-hidden`) ; seule dans une grille, elle porte le nom de l'élément (`alt`, ou `role="img"` et `aria-label` sur la forme).
- Fichiers : `dbd-assets/assets/04-perks/<role>/<perso>/<perk>.png`, `05-pouvoirs/<tueur>/`, `03-personnages/<role>/<slug>/portrait.png`, `06-maps/<royaume>/vue-NN.jpg`, `20-icones-jeu/<catégorie du jeu>/<fichier>.png`.
