# 0007 — Visuels de Behaviour hors dépôt, servis en développement seulement

> Remplacée par l'[ADR 0016](0016-visuels-servis.md) : Q10 tranchée, visuels servis partout.

## Contexte

Question Q10 non tranchée : l'usage des icônes, portraits et key arts de Behaviour dans
l'application n'est pas autorisé à ce jour. La charte exige une interface complète sans eux.

## Décision

- Aucun visuel dans le dépôt ni dans une image Docker. Le référentiel ne porte que des chemins
  relatifs au fonds `dbd-assets/assets`.
- En développement, `Media__Enabled=true` et le conteneur `web` sert `/media/` depuis un montage
  en lecture seule du fonds. En staging et en production, les images valent `null`.
- Le front affiche la forme de la famille, avec son pictogramme maison (initiales jusqu'à
  l'ADR 0011).

## Conséquences

- Trancher Q10 revient à changer une variable et à décider d'où servir les fichiers.
