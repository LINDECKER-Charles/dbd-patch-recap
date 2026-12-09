# BarreFiltres

Filtre le récap par nature, catégorie ou type de patch avec des puces en biseau, comme les filtres d'articles du site, et annonce le nombre de résultats (F4).

**Le consommateur fournit** : le libellé du groupe, les options, l'état de chacune et le compte de résultats recalculé.

- Puce : style `bouton` en 14 px, hauteur `cible-tactile`, fond `surface-haute` découpé en `biseau` sur un pseudo-élément (l'anneau de focus n'est pas coupé). Active : `rouge` ; survol : `rouge-sombre`.
- Chaque puce, « Toutes » comprise, commence par son pictogramme maison (composant Pictogramme), 16 px, décoratif ; le libellé porte le sens.
- `aria-pressed` sur chaque puce ; « Toutes » désélectionne les autres.
- Une rangée qui défile horizontalement sur mobile, sans barre de défilement visible ; elle passe à la ligne sur bureau.
- Le compte (« **37** changements ») est sous la rangée, dans une région `aria-live="polite"`.
- Les filtres se combinent entre groupes (rôle × nature × catégorie) ; le rôle a son propre composant (SelecteurRole).
- Ne pas : colorer une puce avec la couleur de sa nature ; la couleur reste réservée au badge.
