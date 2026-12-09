# 0004 — Nature par règles mesurées ; buff et nerf jamais déduits

## Contexte

La charte et le cadrage interdisent de deviner. Mesure sur échantillons relus à la main :
correctif 20/20, ajout par section « New » 18/20, refonte 20/20. Un lexique buff/nerf atteint
83 % de précision sur moins de 5 % des lignes : la polarité dépend du camp (« decreased
cooldown » est un buff, « decreased speed » un nerf, selon qui le porte).

## Décision

- Natures attribuées par règles dont la précision a été mesurée ; chaque bloc garde la règle qui
  a décidé (`nature_rules`), pour audit et rejeu.
- `buff` et `nerf` ne sont jamais attribués automatiquement. La proposition du lexique est
  conservée (`nature_suggestion`) sans être affichée.
- Par défaut : `unclassified` (« Non classée »).

## Conséquences

- Hors correctifs, environ trois changements sur quatre restent « Non classée ».
- Une classification validée (relecture humaine ou modèle de langage contrôlé) pourra remplir
  buff et nerf sans changer le contrat.
