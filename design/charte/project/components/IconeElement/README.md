# IconeElement

Montre l'élément concerné par un changement : icône de compétence ou de pouvoir, portrait de personnage, ou emplacement vide quand le fonds n'a pas d'image.

**Le consommateur fournit** : la famille de l'élément, l'URL de son image si elle existe, son nom (pour les initiales et le texte alternatif du contexte).

- Compétences : les icônes du site sont déjà en losange avec leur fond. Les afficher telles quelles, `object-fit: contain`, à 56 px dans une carte de changement et 64 px en grille. La couleur de fond varie selon le lot d'export (orange, violet, vert, sans fond) et **ne veut rien dire** : ne jamais la lire comme une rareté.
- Pouvoirs : icône carrée telle quelle.
- Portraits : carré, `object-fit: cover` ; le fond rouge (tueur) ou bleu (survivant) est dans l'image.
- Sélection dans une grille : contour 2 px `rouge` décalé de 2 px, plus `lueur-rouge` (classe `pr-icone--choisie`). La lueur seule ne suffit pas.
- Emplacement vide — add-ons, objets et offrandes n'ont aucune image dans le fonds (le site officiel ne les publie pas) : forme de la famille en `surface-haute`, deux initiales du nom anglais en `texte-doux`. Compétence : `losange` ; add-on et objet : `biseau` ; offrande : `rayon-rond`. Ne pas aller chercher ces images sur les sites écartés du fonds.
- L'image est décorative quand le nom est écrit à côté (`alt=""`) ; seule dans une grille, son `alt` est le nom de l'élément.
- Fichiers : `dbd-assets/assets/04-perks/<role>/<perso>/<perk>.png`, `05-pouvoirs/<tueur>/`, `03-personnages/<role>/<slug>/portrait.png`.
