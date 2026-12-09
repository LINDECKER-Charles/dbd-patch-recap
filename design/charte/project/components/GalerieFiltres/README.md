# GalerieFiltres

Filtre le récap par élément avec les portraits et les icônes des éléments de la période, sans liste déroulante ni sélecteur imbriqué : on touche une tête ou une icône.

**Le consommateur fournit** : les rangées (type, éléments, comptes de changements et de correctifs de chacun), la sélection et le nom de chaque élément choisi, l'action qui mène aux résultats.

- Une rangée par type, toutes visibles, dans l'ordre Tueurs, Survivants, Pouvoirs, Compétences, Add-ons, Objets, Offrandes, Maps. En-tête : le type en `pr-legende`, le nombre d'éléments changés en `texte`, puis « + N avec correctifs seuls » en romain.
- Entrée (`pr-galerie__entree`) : bouton à bascule (`aria-pressed`), IconeElement et nom anglais (`lang="en"`). Pastille (`pr-galerie__badge`, `rayon-rond`) : nombre de changements, muette pour les lecteurs d'écran ; le nom accessible dit les comptes.
- Choisie : anneau de sélection sur le cadre du visuel (contour 2 px `rouge` décalé de 2 px, `lueur-rouge`), jamais sur l'emplacement vide découpé.
- Ordre dans une rangée : éléments changés, puis, après le repère `pr-galerie__repere` (« Correctifs seuls », muet), ceux qui n'ont que des correctifs (`pr-galerie__entree--seuls` : nom en `texte-discret`, visuel atténué tant qu'il n'est ni survolé ni choisi).
- Moins de 1024 px : tuiles compactes de 64 × 62 px (visuel 40 px, nom sur une ligne avec ellipse, nom complet en infobulle), une ligne qui défile par rangée. Bureau : grille de 8 colonnes, visuel 48 px, nom sur deux lignes, deux lignes rendues et « Tout afficher (N) » ; le repère y devient un filet avant la première entrée « correctifs seuls ».
- Sélection au-dessus des rangées : puces rouges (`pr-puce pr-galerie__puce` : icône 24 px, nom, ×), « Tout effacer », puis l'action de l'écran (« Voir les N changements »).
- Clavier : un seul arrêt Tab par rangée, flèches, Début et Fin dans la rangée.
- Ne pas : cacher une rangée derrière une divulgation ou une feuille ; afficher une clé technique à la place d'un nom.
