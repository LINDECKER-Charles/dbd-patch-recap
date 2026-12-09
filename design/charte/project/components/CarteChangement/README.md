# CarteChangement

L'unité du récap : un élément, ce qui lui est arrivé, et d'où vient l'information.

**Le consommateur fournit** : l'icône (voir IconeElement), le type d'élément et son propriétaire (« Compétence · Meg Thomas »), le nom de l'élément, une ou plusieurs natures, le type du patch, le texte du changement tel qu'écrit dans la note (anglais, `lang="en"`), la référence source (version et section), et, en vue état net, le nombre d'étapes sur la période.

- Fond `surface`, marge `espace-4`, icône 56 px à gauche, coins `rayon-nul`. Écart entre cartes : `espace-3`.
- Ordre de lecture : type (`meta`) → nom (`titre-carte`) → badges → texte (`corps`) → pied (étapes à gauche, source à droite).
- Le texte du changement n'est jamais reformulé : c'est la ligne de la note. Une traduction éventuelle (Q6) s'affichera en plus, jamais à la place.
- Le pied porte toujours la source (F9) : un geste mène à la note d'origine.
- « Modifiée 2 fois sur la période » ouvre l'état net de l'élément (F2).
- Retrait : ajouter `pr-change--retrait`, le nom est barré.
- Noms longs (« Hex: No One Escapes Death », « The Lich – Vecna ») : retour à la ligne, jamais de troncature.
- Ne pas : de bordure colorée sur un côté, de couleur de fond selon la nature, de texte en capitales.
