# EtatNet

Résume un élément modifié plusieurs fois sur la période : son état au début, son état à la fin, et la chaîne des changements entre les deux (F2).

**Le consommateur fournit** : l'élément, les bornes de l'intervalle (versions), le texte de l'état initial et final, la liste ordonnée des étapes (version, nature, ligne d'origine).

- Avant puis Après, empilés sur mobile, côte à côte dès 720 px.
- Dans les blocs, ce qui a changé : `<del>` (texte-doux, barré) avant, `<ins>` (souligné `or`) après. Le reste du texte est identique et non marqué.
- Les étapes reprennent le badge de nature et la version (`version`, chiffres tabulaires), du plus ancien au plus récent.
- La synthèse (« 3 changements entre 10.1.0 et 10.3.1 ») est en français ; les lignes citées restent en anglais (`lang="en"`).
- Si l'état initial ou final n'est pas connu, écrire « État non documenté avant 10.1.0 » plutôt que de déduire.
