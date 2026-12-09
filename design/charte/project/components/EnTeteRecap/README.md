# EnTeteRecap

Haut de l'écran Récap : la période couverte et son bilan en une phrase (UC1, F8).

**Le consommateur fournit** : la date de début (ou la version, convertie en date), la date de fin si ce n'est pas aujourd'hui, les comptes (patchs, changements, compétences touchées).

- Légende `meta` : « Depuis votre dernière partie » quand la date mémorisée est utilisée, sinon « Du … au … ».
- Date en `titre-ecran`, en capitales, au format court français (« 15 sept. 2026 »).
- Bilan en `corps`, `texte-doux`, chiffres en `texte` gras.
- Fond : dégradé de `rouge-nuit` vers `fond`. Sur bureau, la vue `Textures/fog-background.jpg` peut s'ajouter sous le dégradé (Q10).
- Actions : « Changer la période » (secondaire) et la bascule « Vue chronologique » (discrète).
