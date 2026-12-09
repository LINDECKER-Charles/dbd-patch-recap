# 0016 — Visuels servis partout, copies dérivées versionnées sous Git LFS

## Contexte

Les ADR 0007, 0011 et 0013 réservaient les visuels de Behaviour au développement, faute d'avoir
tranché Q10 : en staging et en production, toutes les images valaient `null`, et l'interface
n'affichait que les pictogrammes maison. L'utilisateur tranche Q10 le 9 décembre 2026 : les
visuels réunis dans le fonds de `dbd-assets` (site officiel, fiches archivées, icônes du jeu)
sont servis dans tous les environnements, et versionnés dans le dépôt, sous Git LFS.

Le fonds pèse 1,3 Go, dont plus de 800 Mo pour les seuls chemins que l'API peut émettre : des key arts
et des fonds en 4K là où l'interface affiche au plus 64 px (icônes) ou 300 px de haut (fiche).
Git LFS n'est pas gratuit pour un dépôt public : le compte inclut 10 Gio de stockage et 10 Gio
de bande passante par mois, et chaque checkout qui tire les objets en consomme.

## Décision

- **Copies dérivées.** `tools/catalog/build_media.py` dérive, pour chaque chemin que l'API peut
  émettre (champs `icon`, `portrait`, `render`, `background`, `views` et `keyart` du référentiel,
  index des icônes du jeu), une copie WebP à sa taille d'affichage triplée (mobile d'abord), sans
  métadonnée (EXIF, XMP ; profil ICC converti en sRGB). Les glyphes du jeu sont sans perte, le
  reste avec perte ; une icône animée du site officiel (GIF) reste animée. Le dépôt versionne
  ces copies sous `media/`, et non les originaux, qui restent dans `dbd-assets`.
- **Chemins inchangés.** `<fonds>/<chemin>` donne `media/<chemin>.webp`. L'API émet toujours
  `/media/<chemin>`, et nginx sert la copie (`try_files $uri.webp`). Le référentiel garde les
  chemins du fonds, qui disent la provenance.
- **Dans l'image web.** Le Dockerfile copie `media/` dans `/srv/media`, et le build refuse un
  dossier vide ou contenant un pointeur Git LFS. Seul le job de build tire les objets
  (`lfs: true`). `Media__Enabled` est vrai partout, et le développement sert la même image au
  lieu de monter le fonds.
- **Promotion.** `media/` entre dans le contenu que la promotion compare entre `:staging` et
  `main`.
- **Cohérence.** `scripts/tests/test_medias.py` exige une copie pour chaque chemin émis, aucune de
  trop, toutes sous Git LFS. Un référentiel régénéré sans relancer `build_media.py` échoue en CI.

## Conséquences

- 2 336 visuels, environ 97 Mo sous Git LFS. Un build tire ce volume sur le quota mensuel de
  10 Gio, soit une centaine de builds par mois ; quota épuisé, le checkout du build échoue.
- Les visuels restent la propriété de Behaviour Interactive, hors des droits du dépôt
  ([media/README.md](../../media/README.md)). Le dépôt public les redistribue désormais, au lieu
  de les seulement afficher. Un objet LFS poussé ne s'efface ni par une réécriture d'historique
  ni par le retrait du fichier : seulement en supprimant le dépôt, ou par le support de GitHub.
- Les pictogrammes maison de l'ADR 0011 restent le repli d'une image absente ou en échec.
- Ajouter ou changer un visuel : mettre à jour le référentiel, puis relancer
  `python -I -X utf8 tools/catalog/build_media.py <dbd-assets>`, qui écrit les seules copies
  changées et retire les orphelines.
- Remplace « staging et production restent sans image » des ADR 0007, 0011 et 0013.
