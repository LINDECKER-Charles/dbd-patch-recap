Ce qui a changé dans Dead by Daylight depuis votre dernière partie.

DBD Patch Recap est une application Angular + Ionic + Capacitor, mobile d'abord. Sa charte reprend la direction artistique du site officiel deadbydaylight.com — fond noir, rouge de marque, capitales condensées, formes biseautées — et y ajoute ce que le site n'a pas besoin de dire : la nature d'un changement, le type d'un patch, la source d'une ligne.

- Chaque jeton cite dans sa note son nom d'origine sur le site ; ceux marqués « Ajout charte » n'y existent pas.
- Les visuels du jeu se prennent dans le fonds trié `../dbd-assets/assets` (dépôt voisin `dbd-assets`), indexé par `dbd-assets/index/assets.csv` ; le groupe Exemples n'en montre qu'un échantillon.

## Statut

**Application non officielle.** Elle n'est ni produite ni approuvée par Behaviour Interactive.

- La marque de l'application est son nom, composé en Roboto Condensed gras capitales. Le logo Dead by Daylight, le logo Behaviour et les logos de chapitres ne servent jamais de logo, d'icône d'app ou d'écran de lancement.
- L'icône de l'application est `assets/icone-app-dbd-patch-recap.png` (1024 px) : une feuille de patch cochée sur un losange `rouge` texturé, fond noir. Favicon, icône d'écran d'accueil et icônes du bureau en sont des réductions, sans recadrage.
- L'écran À propos porte la mention : « Application non officielle, sans lien avec Behaviour Interactive. Dead by Daylight et ses visuels appartiennent à Behaviour Interactive Inc. »
- Les visuels du jeu (icônes, portraits, key arts, textures) sont soumis à la question Q10 du cadrage. Tant qu'elle n'est pas tranchée, l'interface doit rester complète sans eux : chaque image a un emplacement de repli (voir Iconographie).

## Principes

1. **Lisible avant d'être atmosphérique.** Le site vend une ambiance ; l'application fait lire des changements. Le texte est blanc sur noir, en 16 px minimum pour le corps ; les textures et key arts restent en marge du contenu.
2. **La source à un geste.** Chaque changement affiché mène à la ligne de la note d'origine (F9). Le texte d'une note n'est jamais reformulé.
3. **Le sens ne tient jamais à la couleur seule.** Nature, rôle et type de patch s'écrivent toujours en toutes lettres, avec un glyphe quand il y en a un.
4. **Sombre et anguleux, comme le jeu.** Coins droits, biseaux, capitales condensées, un seul rouge.

## Contenu et ton

- **Vouvoiement**, phrases courtes, verbes à l'infinitif sur les boutons (« Voir le récap », « Changer la période »).
- **Interface en français, contenu du jeu en anglais.** Les noms d'éléments (« Sprint Burst », « The Trapper ») et le texte des notes restent tels que publiés, en anglais, balisés `lang="en"`. Une traduction (Q6) s'ajoutera à côté, jamais à la place.
- **Capitales par le style, jamais dans la donnée.** On saisit « Voir le récap » ; le style `bouton` l'affiche en capitales.
- **Formats** : date courte « 15 sept. 2026 » ; version telle que publiée, « 10.3.0 », « 10.2.2b » ; nombres en chiffres (« 3 changements »), espace insécable avant « : » et dans « 1 116 ».
- **Ne jamais deviner.** « Non classée », « État non documenté avant 10.1.0 » valent mieux qu'une déduction.

### Lexique de l'interface

Le cadrage emploie le vocabulaire de la communauté ; l'interface prend les termes de la version française officielle du jeu quand elle en a.

| Terme du cadrage | Libellé à l'écran | Remarque |
|---|---|---|
| killer | Tueur, Tueurs | Site officiel FR |
| survivant | Survivant, Survivants | Site officiel FR |
| perk | Compétence, Compétences | Site officiel FR |
| pouvoir | Pouvoir | Site officiel FR |
| add-on | Add-on | Pas de libellé FR relevé dans le fonds : à confirmer |
| objet, offrande, map | Objet, Offrande, Map | |
| chapitre, mid-chapter | Chapitre, Mi-chapitre | |
| PTB, hotfix, bugfix, backend | PTB, Hotfix, Bugfix, Backend | Termes des notes, gardés |
| ajout, buff, nerf, rework | Ajout, Buff, Nerf, Refonte | « Refonte » : ajout charte |
| retrait, correctif, confort, non classée | Retrait, Correctif, Confort, Non classée | |

### Messages

| Situation | Texte |
|---|---|
| Récap vide | « Aucun changement entre le 15 sept. et le 1 déc. 2026. » |
| Recherche sans résultat | « Aucun élément ne correspond à « vecna ». Vérifiez l'orthographe ou essayez un ancien nom. » |
| Hors ligne | « Hors ligne : récap enregistré le 1 déc. 2026. » |
| Erreur de chargement | « Le récap n'a pas pu être chargé. Réessayer » (le dernier mot est le bouton) |

## Couleurs

Un seul thème, Nuit : l'application suit le jeu et le site, qui n'ont pas de version claire. Les noms à utiliser sont ceux de `tokens.json` (`var(--rouge)`, etc.).

### Fonds

| Jeton | Valeur | Emploi |
|---|---|---|
| `fond` | #000000 | Fond de page |
| `fond-barre` | #0a0c10 | Barre d'app, barre d'onglets, champ de recherche |
| `surface` | #121212 | Cartes, éléments de liste, feuilles |
| `surface-haute` | #292d2e | Champs, puces inactives, étiquettes de maintenance, emplacements vides, filets |

### Texte

| Jeton | Valeur | Emploi |
|---|---|---|
| `texte` | #ffffff | Texte principal, partout |
| `texte-doux` | #b3b8bc | Secondaire : méta, placeholder, état antérieur barré |
| `texte-discret` | #6f777c | Tertiaire, contrôle désactivé. 4,6:1 sur `fond` seulement : sur les surfaces, réservé au grand texte |

### Marque

| Jeton | Valeur | Emploi |
|---|---|---|
| `rouge` | #cc0000 | Bouton principal, puce active, étiquette Chapitre, barre de titre de section. **Aplat ou contour, jamais texte courant** (3,6:1) |
| `rouge-survol` | #990f0f | Survol et appui des aplats rouges |
| `rouge-sombre` | #690504 | Étiquette Mi-chapitre, survol du bouton secondaire, lueur de sélection |
| `rouge-nuit` | #300303 | Haut du dégradé de l'en-tête de récap |
| `or` | #ffc969 | Accent rare : Ajout, PTB, ce qui est nouveau |
| `or-sombre` | #624118 | Fond de l'étiquette PTB |

### Rôles

`role-tueur` (#aa1a18) et `role-survivant` (#2e63a1) ne servent qu'au rôle : segment actif du sélecteur, pastille. Ils ne passent pas 3:1 en simple marque sur `surface` : le libellé ou le pictogramme les accompagne toujours.

### Natures de changement

Couleurs ajoutées par la charte ; le site n'en a pas l'usage.

| Nature | Jeton | Valeur | Glyphe | Sur `surface` |
|---|---|---|---|---|
| Ajout | `nature-ajout` | = `or` | + | 12,3:1 |
| Buff | `nature-buff` | #5ad1e6 | ▲ | 10,4:1 |
| Nerf | `nature-nerf` | #ff8a4c | ▼ | 8,0:1 |
| Refonte | `nature-refonte` | #c9a0ff | rotation | 8,9:1 |
| Retrait, Correctif, Confort, Non classée | `nature-neutre` | = `texte-doux` | ×, ✓, étincelle, ? | 9,4:1 |

Buff et Nerf s'opposent sur l'axe bleu–orange, distinct pour les trois formes de daltonisme courantes, et par la forme du glyphe. Nerf n'est jamais le rouge de marque, Buff jamais vert.

### Règles

- Une seule couleur saturée par composant : un badge de nature ne se pose pas sur une étiquette rouge.
- Pas de dégradé hors l'en-tête de récap (`rouge-nuit` → `fond`), pas de bordure colorée sur un seul côté.
- Texte sur image : toujours sur `voile` (noir à 65 %).

## Typographie

| Famille | Jeton | Emploi |
|---|---|---|
| Roboto Condensed 400 et 700 | `--font-titre` | Titres, boutons, étiquettes, versions |
| Roboto 400 et 700 | `--font-texte` | Corps, citations, méta |

Le site compose ses titres en **Impact Label**, une fonte à l'aspect d'étiqueteuse. Sa licence n'est publiée nulle part (« All rights reserved ») : elle reste une référence, hors de l'application. Roboto Condensed (Apache 2.0), le texte des boutons et menus du site, la remplace.

| Style | Taille / interligne | Graisse | Emploi |
|---|---|---|---|
| `titre-ecran` | 40/40 | 700, capitales | Titre d'écran (80 px sur bureau) |
| `titre-page` | 28/32 | 700, capitales | Fiche élément, fiche patch |
| `titre-section` | 24/28, +0,05em | 700, capitales | Catégorie du récap |
| `titre-carte` | 20/24 | 700 | Nom d'élément, casse d'origine |
| `version` | 20/24 | 700, chiffres tabulaires | Numéros de version |
| `bouton` | 16/16, +0,05em | 700, capitales | Boutons, segments, puces |
| `etiquette` | 12/16, +0,05em | 700, capitales | Type de patch, nature |
| `corps` | 16/24 | 400 | Texte d'un changement |
| `corps-petit` | 14/20 | 400 | Résumés, aide, étapes |
| `citation` | 15/22 | 400 | Texte d'origine cité |
| `meta` | 12/16, +0,05em | 700, capitales | Type d'élément, date, chemin de source |

- 12 px est le plancher : le site descend à 11 px, pas l'application.
- Les fichiers de `fonts/` sont ceux du site : sous-ensembles de 234 glyphes qui couvrent le français (accents, « », ’, …, œ) mais pas les flèches ni les formes (→, ▲, ▼, ✓). Les glyphes de l'interface sont donc des SVG. En production, embarquer Roboto et Roboto Condensed complets (Google Fonts, Apache 2.0), servis depuis l'application.

## Espaces, formes, ombres, mouvement

- **Espaces** : pas de 4 px (`espace-1` 4 → `espace-12` 48). Marge d'écran et marge de carte `espace-4` (16 px), écart entre cartes `espace-3`, entre catégories `espace-8`.
- **Cible tactile** : `cible-tactile`, 44 × 44 px minimum pour tout ce qui se touche.
- **Coins** : `rayon-nul` partout. `rayon-media` (5 px) pour les vignettes d'image, `rayon-rond` pour l'offrande et la pastille de compteur.
- **Formes** : `biseau`, le parallélogramme des onglets et étiquettes du site, pour étiquettes de patch, puces et barre de titre ; `losange` pour l'emplacement d'une compétence. Une découpe coupe l'anneau de focus : sur un contrôle, découper un pseudo-élément de fond, jamais le contrôle.
- **Ombres** : `lueur-rouge` pour un élément choisi dans une grille, avec un contour 2 px `rouge`, `ombre-portee` pour une feuille ou un menu flottant, `ombre-interne` pour le creux d'une vignette. Pas d'ombre sur les cartes : la surface suffit.
- **Focus** : contour `focus` 2 px décalé de 2 px, doublé d'`ombre-focus` (halo noir), repris du `:focus` du site. Jamais supprimé.
- **Mouvement** : 0,3 s pour les changements de couleur, 0,5 s pour les ouvertures, comme le site. Rien ne bouge seul ; sous `prefers-reduced-motion`, aucune transition.

## Iconographie

- **Compétences** : les icônes du site, déjà en losange avec leur fond, affichées telles quelles (`object-fit: contain`), 56 px en carte de changement, 64 px en grille. La couleur du fond change selon le lot d'export (orange, violet, vert, transparent) et ne signifie rien : ni rareté, ni rôle. Fichiers : `dbd-assets/assets/04-perks/<tueurs|survivants>/<personnage>/<compétence>.png`.
- **Pouvoirs** : icône carrée, `05-pouvoirs/<tueur>/<pouvoir>.png`.
- **Personnages** : portrait carré à fond rouge (tueur) ou bleu (survivant) intégré, `03-personnages/<role>/<slug>/portrait.png` ; rendus plein pied (`rendu.png`) pour la fiche élément.
- **Tout a une icône** (ADR 0011). Le site officiel ne publie aucune image d'add-on, d'objet ni d'offrande, ni de vue par map ; le fonds n'en a donc pas. Ne pas aller les chercher sur les wikis et sites communautaires écartés du fonds. À la place, l'image la plus proche qu'a le fonds (règle Icône de l'API) :
  - add-on ou objet d'un tueur : l'icône de son pouvoir, posée dans le biseau de la famille (`surface-haute`) pour ne pas passer pour le pouvoir ;
  - map : la première vue de son royaume, recadrée (`pr-icone--vue`).
- **Pictogrammes maison** (composant Pictogramme) : sans image du tout (add-on de survivant, offrande, compétence générale, personnage sous licence, et partout sous Q10), le pictogramme de la famille, en `texte-doux` dans la forme de la famille. Tracés originaux au trait, aucun visuel de Behaviour : servis en production. Les puces de filtre et le sélecteur de rôle portent aussi le leur.
- **Rôles** : pictogrammes maison `tueur`, `survivant`, `les-deux`, toujours à côté du libellé. `Pictogrammes/killer-icon.png` et `survivor-icon.png` restent une référence du site, sous Q10.
- **Interface** : glyphes SVG 12 à 16 px, trait 1,5 à 2 px, `currentColor` (voir BadgeNature, ReferenceSource, ChampRecherche). Pour les icônes système (onglets, retour, partage), Ionicons en variante pleine (`-sharp` de préférence, coins droits) ; à valider, aucune icône d'interface du site n'étant réutilisable.

## Imagerie

- **Key arts de chapitre** (`07-chapitres/<n>-<slug>/keyart.*`) : seulement dans la chronologie et la fiche patch d'un chapitre, en 16:9, décoratives.
- **Vues de maps** (`06-maps/<map>/vue-NN.jpg`) : fiche d'une map ; la première, recadrée au carré, sert d'icône aux maps du royaume.
- **Textures** (`Textures/`) : brouillard et sections du site, en fond d'en-tête sur bureau seulement, toujours sous `voile` ou dégradé.
- Aucun texte d'interface incrusté dans une image ; aucune image recadrée sur un visage pour illustrer un changement.

## Mise en page

- Mobile de référence 390 px, une colonne, marges `espace-4`. Barre d'onglets en bas : Récap, Chronologie, Recherche.
- Bureau (Q8) : colonne de lecture `largeur-lecture` (720 px) centrée ; le titre d'écran passe à 80 px.
- Ordre de l'écran Récap : EnTeteRecap → SelecteurRole → galerie de filtres → BarreFiltres → par catégorie, EnTeteCategorie puis CarteChangement.
- Galerie de filtres (récap, composant GalerieFiltres) : portraits et icônes des éléments de la période, une rangée par type (Tueurs, Survivants, Pouvoirs, Compétences, Add-ons, Objets, Offrandes, Maps), toutes visibles. Chaque entrée est un bouton à bascule ; choisie, son cadre prend l'anneau de sélection (contour 2 px `rouge` décalé de 2 px, `lueur-rouge`), posé sur un cadre sans découpe pour que le losange ou le biseau d'un emplacement vide ne le rogne pas. Pastille de compteur (`rayon-rond`) : nombre de changements. Dans une rangée, les éléments changés d'abord, puis ceux qui n'ont que des correctifs, en `texte-discret` et visuel atténué, après un repère court. Sous les rangées, une zone de sélection de la hauteur d'une cible tactile, présente dès le premier rendu (« Choisissez un portrait ou une icône pour filtrer »), collée au bas de l'écran tant que la galerie défile : après un choix, les puces rouges (icône 24 px, nom, ×) sur une ligne qui défile, « Tout effacer » et l'action « Voir les N changements ». Choisir n'insère ni ne décale rien au-dessus des tuiles. Le titre « Filtrer par » est lu, pas affiché. Tuiles compactes à toutes les largeurs (visuel 40 px, nom sur une ligne, cible 64 × 62 px) ; moins de 1024 px, une ligne qui défile par rangée ; bureau, grille de 10 colonnes, deux lignes, « Tout afficher (N) » déplie sur place.

## Accessibilité

| Paire | Contraste | Statut |
|---|---|---|
| `texte` sur `fond` / `surface` / `surface-haute` | 21 / 18,7 / 13,9 | AA |
| `texte-doux` sur `fond` / `surface` / `surface-haute` | 10,5 / 9,4 / 7,0 | AA |
| `texte-discret` sur `fond` | 4,6 | AA |
| `texte-discret` sur `surface` / `surface-haute` | 4,1 / 3,05 | Grand texte seulement (valeur du site gardée) |
| `texte` sur `rouge` / `role-tueur` / `role-survivant` | 5,9 / 7,3 / 6,2 | AA |
| `or` sur `or-sombre` | 6,0 | AA |
| `rouge` sur `fond` | 3,6 | Aplat, contour ou texte ≥ 24 px seulement |
| `bordure` sur `surface` / `surface-haute` | 4,1 / 3,05 | Seuil 3:1 des contrôles |
| Natures sur `surface` | 8,0 à 12,3 | AA |

- Texte d'origine balisé `lang="en"` pour la synthèse vocale.
- Comptes de résultats dans une région `aria-live="polite"`.
- Les images d'éléments sont décoratives quand le nom est écrit à côté.

## Correspondance Ionic

À poser dans `src/theme/variables.scss`, après génération des variables depuis `tokens.json`.

| Variable Ionic | Jeton |
|---|---|
| `--ion-background-color` | `fond` |
| `--ion-text-color` | `texte` |
| `--ion-toolbar-background`, `--ion-tab-bar-background` | `fond-barre` |
| `--ion-item-background`, `--ion-card-background` | `surface` |
| `--ion-border-color` | `surface-haute` |
| `--ion-color-primary` / `-contrast` / `-shade` | `rouge` / `texte` / `rouge-survol` |
| `--ion-color-medium` | `texte-doux` |
| `--ion-font-family` | `--font-texte` |
| `--ion-tab-bar-color-selected` | `texte` (avec indicateur `rouge`) |

Mode Ionic : `md` sur les deux plateformes, pour garder les coins droits et la même typographie partout.

## Composants

| Groupe | Composants |
|---|---|
| Actions | Bouton, SelecteurRole, CaseACocher |
| Statuts | EtiquettePatch, BadgeNature |
| Contenu | IconeElement, CarteChangement, EtatNet, ReferenceSource |
| Navigation | BarreFiltres, GalerieFiltres, ChampRecherche, EnTeteCategorie, EnTeteRecap, ElementChronologie |

Les classes `pr-*` de `components/bundle.css` sont la référence d'implémentation : un composant Angular reprend la classe et le balisage de son aperçu. Les données des aperçus (versions, dates, valeurs) sont fictives.

## Questions ouvertes

- **Q10 — visuels Behaviour** : à trancher avant publication. Sans accord, l'application tourne sur les emplacements vides et les pictogrammes de la charte.
- **Impact Label** : aucune licence trouvée ; ne pas l'embarquer sans accord de son auteur.
- **Libellé français d'« add-on »** : absent du fonds, à relever dans le jeu.
- **Icônes système** : Ionicons proposé, à valider sur maquette.
- **`texte-discret`** : gardé à la valeur du site ; à remonter à #80878c si un usage en petit texte sur surface s'impose.
