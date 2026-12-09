# Contribuer

Merci de votre intérêt pour DBD Patch Recap. Signalements, idées et PR sont les bienvenus.

## Avant de commencer

- **Une faille de sécurité** ne passe jamais par une issue : suivez [SECURITY.md](SECURITY.md).
- **Un bug ou une idée** : ouvrez d'abord une issue avec le modèle adapté. Pour une PR non
  triviale, attendez d'être d'accord sur l'approche, afin de ne pas travailler pour rien.
- Les échanges suivent le [code de conduite](CODE_OF_CONDUCT.md).

## Droits sur les contributions

Le dépôt est public, mais son code est publié **tous droits réservés** : vous pouvez le lire, mais
pas le réutiliser hors de ce dépôt. En proposant une contribution, vous déclarez en être l'auteur
et acceptez qu'elle soit intégrée et distribuée sous ces mêmes conditions. Les visuels de
`media/` appartiennent à Behaviour Interactive ([media/README.md](../media/README.md)).

## Mettre en place le poste

Prérequis : Docker, Git LFS, .NET 10, Node 22 (`front/.nvmrc`) et Python 3.

```bash
git lfs install             # avant le clone : les visuels de media/ sont sous Git LFS
git clone https://github.com/LINDECKER-Charles/dbd-patch-recap.git
```

Puis la pile locale, en suivant le [README](../README.md#démarrer-en-local). Aucun secret n'est
nécessaire en développement (`.env.example`), et aucun ne doit entrer dans le dépôt : le dépôt est
public, historique compris.

## Branches

- Partez de `dev` et visez `dev` : c'est la seule branche qui accepte des PR.
- `test` est alimentée par la CI (staging) et `main` par la promotion en production, que font
  les mainteneurs : n'ouvrez jamais de PR vers elles.
- Nommez la branche `type/description-courte`, par exemple `fix/fiche-perk-vide` : même type que
  le commit, `kebab-case`, sans accent.

## Commits

[Conventional Commits](https://www.conventionalcommits.org/fr/), **en français** :
`type(scope): description` à l'infinitif, sans majuscule initiale ni point final, 72 caractères au
plus. Exemple : `fix(front): afficher le pictogramme quand l'icône échoue`.

| Chemin | Scope |
|---|---|
| `back/**`, `tools/catalog/**` | `back` |
| `front/**` | `front` |
| `design/**` | `design` |
| `media/**` | `media` |
| `docker/**`, `compose*.yaml`, `scripts/**` | `infra` |
| `.github/**` | `ci` |
| `docs/**` | `docs` |

Un commit traite un seul sujet.

## Vérifier avant la PR

La CI rejoue ces vérifications. Une PR rouge n'est pas relue.

```bash
# back/
dotnet build DbdPatchRecap.slnx -c Release && dotnet test DbdPatchRecap.slnx -c Release

# front/
npm ci && npm run lint && npm test && npm run build

# racine : livraison, compose, visuels
python3 -m unittest discover -s scripts/tests
```

- Un changement de comportement s'accompagne de ses tests.
- Les visuels de `media/` ne s'éditent pas à la main : ils se régénèrent avec
  `tools/catalog/build_media.py`, à partir du fonds de `dbd-assets`
  ([ADR 0016](../docs/adr/0016-visuels-servis.md)).
- Une décision d'architecture prend un ADR dans `docs/adr/`.

## Relecture

Les PR sont fusionnées par commit de fusion, jamais par squash : la promotion vers la production
compare l'historique.
