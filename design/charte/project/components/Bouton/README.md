# Bouton

Déclenche une action ; trois variantes, une seule principale par écran.

**Le consommateur fournit** : le libellé (verbe à l'infinitif, 1 à 4 mots, saisi en casse normale : la capitale vient du style `bouton`), l'action, et `disabled` ou `aria-disabled="true"` quand l'action est impossible.

| Variante | Classe | Quand |
|---|---|---|
| Principale | `pr-btn pr-btn--principal` | L'action pour laquelle l'écran existe : « Voir le récap », « Relancer depuis ma dernière partie ». Fond `rouge`, survol `rouge-survol`. |
| Secondaire | `pr-btn pr-btn--secondaire` | Action utile mais pas centrale : « Changer la période ». Contour 2 px `rouge`, survol `rouge-sombre`. |
| Discrète | `pr-btn pr-btn--discret` | Bascule de vue, lien d'action dans une carte. Texte souligné. |

- Hauteur minimale `cible-tactile` (44 px), coins `rayon-nul`, transition 0,3 s du site.
- Focus : anneau `focus` + `ombre-focus`, jamais supprimé.
- Désactivé : fond `surface-haute`, texte `texte-discret` (3,05:1, admis pour un contrôle désactivé) ; dire pourquoi à côté (« Hors ligne »).
- Texture de pinceau du site (`Textures/button-texture.png`) : seulement sur le bouton principal de l'écran d'accueil, et seulement si la question Q10 (droits des visuels) est levée.
- Ne pas : deux boutons principaux côte à côte, un bouton en `or`, un libellé en capitales dans la donnée.
