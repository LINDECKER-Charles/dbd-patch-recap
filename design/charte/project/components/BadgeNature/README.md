# BadgeNature

Dit la nature d'un changement — Ajout, Buff, Nerf, Refonte, Retrait, Correctif, Confort ou Non classée — par un glyphe, un mot et une couleur.

**Le consommateur fournit** : la nature calculée par l'ingestion. Une nature non déterminée reste « Non classée », jamais devinée.

| Nature | Classe | Glyphe | Couleur |
|---|---|---|---|
| Ajout | `pr-nature--ajout` | + | `nature-ajout` (or) |
| Buff | `pr-nature--buff` | ▲ | `nature-buff` (cyan) |
| Nerf | `pr-nature--nerf` | ▼ | `nature-nerf` (orange) |
| Refonte | `pr-nature--refonte` | rotation | `nature-refonte` (lilas) |
| Retrait | `pr-nature--retrait` | × | `nature-neutre` |
| Correctif | `pr-nature--correctif` | ✓ | `nature-neutre` |
| Confort | `pr-nature--confort` | étincelle | `nature-neutre` |
| Non classée | `pr-nature--non-classee` | ? | `nature-neutre`, contour pointillé |

- Le sens tient sans la couleur : glyphe et mot toujours présents. Buff et Nerf s'opposent par la forme (▲/▼) et par l'axe bleu/orange, lisible par un œil daltonien.
- Contour 1 px dans la couleur de la nature, fond transparent, style `etiquette`. Contrastes sur `surface` : 8:1 à 12,3:1.
- Glyphes : SVG 12 px de la charte (voir l'aperçu), `aria-hidden="true"`. En production, les icônes équivalentes d'Ionicons conviennent (`add`, `caret-up`, `caret-down`, `sync`, `close`, `checkmark`, `sparkles`, `help`).
- Ne pas : le rouge de marque pour Nerf, le vert pour Buff, un badge sans libellé.
