# CaseACocher

Choix oui / non posé à côté de son libellé : « Retenir comme date de dernière partie », « Afficher les PTB par défaut ».

**Le consommateur fournit** : le libellé (phrase courte, casse normale), l'état coché et le gestionnaire de changement.

- Balisage : `<label class="pr-case"><input class="pr-case__boite" type="checkbox" />Libellé</label>`. L'`input` reste natif (`appearance: none`) : clavier, formulaire et lecteurs d'écran sans ARIA à ajouter.
- Forme : losange de 16 px pivoté (22 px de diagonale) dans une boîte de 24 px, comme le jalon de la chronologie. Le `label` entier est la cible, hauteur minimale `cible-tactile`.
- Décochée : contour 2 px `bordure` (4,6:1 sur `fond`, 4,1:1 sur `surface`), `bordure-claire` au survol.
- Cochée : aplat `rouge`, `lueur-rouge`, coche `sur-plein`. L'état se lit à la coche, pas à la couleur seule.
- Désactivée : contour `surface-haute`, libellé `texte-discret`.
- Focus : anneau `focus` + `ombre-focus` autour de la boîte ; le losange n'est pas découpé par `clip-path`, rien n'est rogné.
- Ne pas : un interrupteur pour un choix qui ne s'applique qu'à l'envoi d'un formulaire, une case sans libellé visible, une case `or`.
