# SelecteurRole

Filtre le récap par rôle : Tueurs, Survivants ou Les deux, comme l'onglet « Killers / Survivors » du site.

**Le consommateur fournit** : la valeur courante (`tueur`, `survivant`, `tous`) et le gestionnaire de changement. Le choix est mémorisé sur l'appareil avec la date de dernière partie.

- `role="radiogroup"`, chaque segment `role="radio"` + `aria-checked` ; flèches gauche/droite pour changer.
- Segment actif : `role-tueur`, `role-survivant` ou `rouge` (Les deux), texte `sur-plein`. Inactif : contour 2 px `bordure-claire`.
- Chaque segment porte son pictogramme maison (`tueur`, `survivant`, `les-deux`, composant Pictogramme), 20 px, décoratif : le libellé porte le sens.
- Pleine largeur sur mobile ; sur bureau, largeur du contenu.
- Ne pas : utiliser le rouge ou le bleu de rôle sans libellé, ni ailleurs que pour le rôle.
