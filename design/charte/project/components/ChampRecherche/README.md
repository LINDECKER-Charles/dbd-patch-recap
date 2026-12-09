# ChampRecherche

Saisie de la recherche plein texte (UC4) : noms actuels ou anciens, contenu des changements.

**Le consommateur fournit** : la valeur, le gestionnaire de saisie (anti-rebond 250 ms), et la liste de résultats affichée dessous.

- Libellé visible au-dessus, style `meta` (« Rechercher un élément »), jamais remplacé par le placeholder.
- Boîte : hauteur `cible-tactile`, contour 1 px `bordure-claire` (le champ « Search here » du site), fond `fond-barre`, coins `rayon-nul`, loupe à droite.
- Placeholder en `texte-doux` : des exemples (« Compétence, tueur, map, mécanique… »), pas une consigne.
- Aide sous le champ en `corps-petit` : « Les anciens noms fonctionnent aussi. »
- Aucun résultat : « Aucun élément ne correspond à « … ». Vérifiez l'orthographe ou essayez un ancien nom. »
