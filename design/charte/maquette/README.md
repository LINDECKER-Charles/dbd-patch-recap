Maquette visuelle de l'application, à ouvrir depuis le disque : `index.html`, produit par
`generateur/generer.py` à partir de la charte (`../project`) et du fonds trié du dépôt voisin
`dbd-assets`. Les visuels sont lus sur place par chemins relatifs, jamais copiés ici ; la page
n'est pas versionnée.

## Générer

Depuis la racine du dépôt, `dbd-assets` cloné à côté et trié :

```powershell
python -I ../dbd-assets/scripts/dbd_vignettes.py   # vignettes WebP du catalogue, incrémental
python -I design/charte/maquette/generateur/generer.py
```

`--fonds <chemin>` désigne un autre emplacement de `dbd-assets`, `--sortie <fichier>` une autre
page. `fontTools`, s'il est installé, ajoute le nombre de glyphes aux spécimens de polices.

## Contenu

| Section | Ce qu'elle montre |
|---|---|
| Écrans | Récap, Chronologie, Fiche élément, Recherche, en cadre mobile 390 × 844 |
| États | Chargement, vide après filtre, période sans changement, hors ligne, erreur de chargement |
| Charte | Couleurs avec contrastes calculés, échelle typographique, polices, formes et mesures, composants |
| Assets | Synthèse par famille, puis chaque fichier avec dimensions, format et poids ; recherche et filtre par rôle ; chaque vignette ouvre l'original |

Personnages, chapitres, icônes et dates de sortie sont réels ; versions et textes des
changements sont des exemples.

## Modules

| Fichier | Rôle |
|---|---|
| `generer.py` | Assemble la page : jetons compilés en variables CSS, polices en base64 (le `file://` bloque les polices chargées) |
| `fonds.py` | Lecture de `index/assets.jsonl`, URL relatives vers originaux et vignettes |
| `briques.py` | Fragments HTML des composants `pr-*` de la charte |
| `ecrans.py` | Écrans et états |
| `planche_charte.py` | Section Charte |
| `catalogue.py` | Section Assets |
| `maquette.css`, `maquette.js` | Mise en page de la maquette, filtres du catalogue |
