# Pictogramme

Pictogrammes maison de DBD Patch Recap : une icône pour tout ce qui n'a pas d'image, et pour chaque choix d'un filtre (ADR 0011). Tracés originaux, aucun visuel de Behaviour : ils sont servis partout, Q10 tranchée ou non.

**Le consommateur fournit** : le nom du pictogramme. Les correspondances avec le contrat (famille d'élément, nature, catégorie, type de patch, rôle) sont fixes : `front/src/app/shared/ui/picto/pictos.ts`.

- Dessin : grille de 24, un seul tracé au trait, sans remplissage, bouts carrés et angles vifs comme les glyphes d'interface. Le trait ne grossit pas avec la taille (`vector-effect: non-scaling-stroke`) : 1,75 px par défaut, 2 px dans une forme d'IconeElement.
- Couleur : `currentColor`. Il prend la couleur du texte de son contexte (`texte` sur une puce, `sur-plein` sur un segment actif, `texte-doux` dans une forme vide) ; jamais la couleur d'une nature ni d'un rôle.
- Tailles : 16 px dans une puce de BarreFiltres, 20 px dans un segment de SelecteurRole, la moitié de la forme dans IconeElement.
- Toujours décoratif (`aria-hidden`) : un libellé voisin, ou le nom accessible de la forme, porte le sens.
- Familles : `tueur` (couteau), `survivant` (buste), `pouvoir` (éclair), `competence` (losange doublé), `addon` (pièce de puzzle), `objet` (caisse à outils), `offrande` (bougie), `map` (carte pliée), `royaume` (arche), `chapitre` (livre ouvert), `mode` (fanion), `systeme` (roue dentée). Une catégorie d'éléments reprend sa famille.
- Natures : `ajout` (plus cerclé), `buff` (flèche haute), `nerf` (flèche basse), `refonte` (flèches en cycle), `retrait` (moins cerclé), `correctif` (insecte, aussi pour le patch de bugfix), `confort` (cœur), `non-classee` (point d'interrogation).
- Autres : `nouveau` (étoile), `interface` (écran), `evenement` (billet), `autre` (trois points), `mi-chapitre` (signet), `ptb` (fiole), `hotfix` (flamme), `backend` (serveurs), `les-deux` (deux bustes), `tout` (quatre cases).
- Source des tracés : `front/src/app/shared/ui/picto/picto-paths.ts`. L'aperçu de cette page en est une copie : un tracé modifié là se recopie ici.
- Ne pas : remplacer un pictogramme par une image du fonds, ni ajouter un pictogramme sans libellé à côté.
