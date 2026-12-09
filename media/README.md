# Visuels servis

Copies WebP dérivées du fonds de `dbd-assets` par `tools/catalog/build_media.py`, servies par
l'image web sous `/media/` ([ADR 0016](../docs/adr/0016-visuels-servis.md)). Stockées sous Git LFS.

Ces visuels (portraits, icônes, key arts, vues de maps, icônes extraites du jeu) sont la
propriété de **Behaviour Interactive Inc.** _Dead by Daylight_ et ses éléments sont des marques
de Behaviour Interactive. Ils ne sont couverts par aucun droit de ce dépôt, et le projet n'est ni
affilié à Behaviour Interactive ni approuvé par elle.

Ne pas modifier à la main : régénérer avec

    python -I -X utf8 tools/catalog/build_media.py <chemin de dbd-assets>
