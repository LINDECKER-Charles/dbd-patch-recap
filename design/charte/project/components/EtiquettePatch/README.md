# EtiquettePatch

Dit le type d'un patch en un mot, sur la chronologie, la fiche patch et les cartes de changement.

**Le consommateur fournit** : le type, l'un des six du modèle de domaine.

| Type | Classe | Rendu |
|---|---|---|
| Chapitre | `pr-patch--chapitre` | Fond `rouge`, texte `sur-plein` |
| Mi-chapitre | `pr-patch--mi-chapitre` | Fond `rouge-sombre`, texte `sur-plein` |
| PTB | `pr-patch--ptb` | Fond `or-sombre`, texte `or` : la seule étiquette dorée, car une PTB n'est pas du live |
| Hotfix | `pr-patch--hotfix` | Fond `surface-haute`, texte `texte` |
| Bugfix | `pr-patch--bugfix` | Fond `surface-haute`, texte `texte` |
| Backend | `pr-patch--backend` | Fond `surface-haute`, texte `texte-doux` |

- Forme `biseau` (clip-path), hauteur 24 px, style `etiquette`. Non focalisable : jamais de lien sur une étiquette.
- La hiérarchie va du plein rouge (gros contenu) au gris (maintenance) ; le libellé reste toujours écrit.
- Libellés figés : « Chapitre », « Mi-chapitre », « PTB », « Hotfix », « Bugfix », « Backend ».
