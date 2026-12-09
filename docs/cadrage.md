# Cadrage

Ce que l'application doit faire, pour qui, et ce qui reste à trancher avant de coder. Les choix
marqués **proposition** sont des positions par défaut, pas des décisions.

## Problème

*Dead by Daylight* publie plusieurs notes par mois : chapitre, mid-chapter, PTB, hotfixes,
bugfixes, mises à jour backend. Entre le 6 octobre et le 1er décembre 2026, Steam compte huit
notes de patch, de `10.2.0` à `10.3.1`, plus deux annonces *PTB to Live*. Un joueur qui revient après trois mois a donc une douzaine de
notes à lire, en anglais, longues, où l'essentiel (un perk retravaillé, un killer nerfé, une
mécanique revue) est noyé dans les correctifs. Un même perk peut changer deux ou
trois fois sur la période, et seule sa dernière version compte encore.

## Promesse

1. **Récap** : « qu'est-ce qui a changé entre telle date et aujourd'hui ? », en une vue lisible
   en quelques minutes.
2. **Historique** : retrouver vite quand et comment un perk, un killer, une map ou une mécanique
   a changé, depuis la sortie du jeu.

Chaque changement affiché renvoie à sa source. L'application ne reformule jamais au point
d'inventer : en cas de doute, le texte d'origine fait foi.

## Utilisateurs

| Profil | Besoin |
|---|---|
| Joueur de retour (cible principale) | Rattraper une période d'absence, en se concentrant sur son rôle (killer ou survivant) et ses persos |
| Joueur régulier | Retrouver l'historique d'un élément précis, vérifier un changement entendu en partie ou en stream |

## Cas d'usage

### UC1 — Récap sur un intervalle

- Début : une date, ou une version (`9.2.0`). Fin : par défaut la dernière version live.
- L'application mémorise la date de « ma dernière partie » pour relancer le récap en un geste.
- Le résultat est groupé par catégorie : nouveau contenu, killers, survivants, perks, add-ons,
  objets, offrandes, maps, systèmes et règles de jeu, interface et confort, événements et modes.
- Filtres : rôle (killer, survivant, les deux), nature du changement (ajout, buff, nerf, rework,
  retrait, correctif), entité précise.
- **Proposition** : vue « état net » par défaut. Un élément modifié plusieurs fois montre son
  état au début de l'intervalle, son état à la fin, et la chaîne des changements entre les deux.
  La vue chronologique patch par patch reste accessible.
- **Proposition** : correctifs de bugs repliés par défaut, PTB exclues par défaut (une PTB
  n'arrive pas toujours telle quelle en live).

### UC2 — Chronologie des patchs

Liste des versions avec date, nom, type (chapitre, mid-chapter, PTB, hotfix, bugfix, backend)
et contenu phare. Le détail d'un patch présente ses changements structurés et le lien vers la
note d'origine.

### UC3 — Fiche d'un élément du jeu

Pour un perk, un killer, un survivant, un add-on, une map : son état actuel, sa date d'arrivée,
la liste chronologique de ses changements, ses anciens noms s'il a été renommé.

### UC4 — Recherche

Plein texte sur les noms et le contenu des changements (« Hex », « gen regression »,
« Dead Hard »), avec tolérance aux fautes et aux anciens noms.

### UC5 — Suivi (hors MVP)

Notification à la sortie d'un nouveau patch, marquage « lu » des changements déjà vus.

## Exigences fonctionnelles du MVP

| Id | Exigence | Critère d'acceptation |
|---|---|---|
| F1 | Récap entre deux dates ou deux versions | Pour un intervalle donné, tous les patchs live de la période sont couverts, aucun hors période |
| F2 | Vue état net par élément | Un perk modifié trois fois sur la période apparaît une fois, avec état initial, état final et les trois étapes |
| F3 | Vue chronologique | Les mêmes changements, groupés par patch, dans l'ordre de sortie |
| F4 | Filtres rôle, catégorie, nature | Les filtres se combinent ; le nombre de résultats se met à jour |
| F5 | Chronologie des patchs et détail | Chaque patch a sa date live, son type et un lien vers sa source |
| F6 | Fiche élément | Historique complet de l'élément, anciens noms inclus |
| F7 | Recherche | Un nom de perk, actuel ou ancien, trouve sa fiche en tête de résultats |
| F8 | Date de dernière partie mémorisée | Relancer le récap depuis cette date demande un seul geste |
| F9 | Traçabilité | Chaque changement affiché porte la référence de la note et de la section d'origine |

## Exigences non fonctionnelles

| Thème | Attente |
|---|---|
| Plateformes | Mobile d'abord (Android, puis iOS) par Capacitor ; bureau en second temps |
| Hors ligne | Le dernier récap et les fiches consultées restent lisibles sans réseau |
| Performance | Récap sur deux ans de patchs servi en moins d'une seconde (p95) côté API. Le volume est modeste : une dizaine d'années, quelques centaines de patchs, quelques dizaines de milliers de lignes de changement |
| Fraîcheur | Un patch live est disponible dans l'application dans les 24 h qui suivent sa publication |
| Fiabilité des données | Les notes brutes sont archivées telles quelles, horodatées et hachées ; la donnée structurée se régénère depuis elles |
| Langue | Interface en français et en anglais. Contenu des notes en anglais, langue de la source officielle (traduction : question ouverte) |
| Identité visuelle | Thème sombre, inspiré de la DA officielle du jeu (voir [feuille de route](#feuille-de-route)) |
| Accessibilité | Contrastes AA, navigation clavier sur bureau, cibles tactiles de 44 px |
| Cadre légal | Projet non commercial, sources et ayants droit crédités (voir [sources de données](sources-de-donnees.md)) |

## Modèle de domaine

Vocabulaire à stabiliser avant le premier schéma.

| Terme | Définition |
|---|---|
| **Patch** | Une version publiée : numéro (`10.3.0`, `10.2.2b`), nom éventuel (« Terrifier »), type, date de PTB, date live |
| **Type de patch** | Chapitre, mid-chapter, PTB, hotfix, bugfix, backend |
| **Note source** | Le document d'origine d'un patch, archivé brut : URL, source, date de collecte, empreinte, contenu |
| **Changement** | Une ligne de note rattachée à un patch, à une section, à zéro ou plusieurs éléments, avec sa nature et son texte d'origine |
| **Nature** | Ajout, buff, nerf, rework, retrait, correctif, confort. Une nature non déterminée reste « non classée » plutôt que devinée |
| **Élément** | Ce qui change : killer, pouvoir, survivant, perk, add-on, objet, offrande, map, royaume, mode, système. Son identité ne dépend pas de son nom |
| **Alias** | Ancien nom ou variante d'écriture d'un élément, daté |
| **Intervalle** | Couple début–fin exprimé en dates ; une version se convertit en sa date live |

## Architecture visée

Orientations, à confirmer par des ADR une fois les questions ouvertes tranchées.

```
sources ──► collecteurs ──► archive brute ──► analyse et normalisation ──► PostgreSQL ──► API ──► Angular / Ionic
            (par source)    (immuable)        (patchs, changements,                     (lecture)  (Capacitor mobile,
                                               éléments, alias)                                     bureau ensuite)
```

- **Ingestion** : un worker .NET par source derrière une interface commune. Il archive le brut,
  puis une étape séparée l'analyse ; une analyse qui s'améliore se rejoue sur toute l'archive
  sans retélécharger.
- **API** : ASP.NET Core en lecture pour le client ; récap, patchs, éléments, recherche.
- **Recherche** : plein texte PostgreSQL (`tsvector`, `pg_trgm` pour la tolérance aux fautes),
  suffisant au volume attendu.
- **Client** : Angular + Ionic, cache local pour le hors-ligne, paramètres utilisateur stockés
  sur l'appareil.
- **Pas de compte utilisateur au MVP** : la seule donnée personnelle (date de dernière partie)
  reste sur l'appareil.

## Questions ouvertes

| # | Question | Proposition |
|---|---|---|
| Q1 | Source principale des patch notes depuis la fermeture des forums officiels | Annonces Steam en continu ; historique à reconstituer, voir [sources](sources-de-donnees.md) |
| Q2 | Forme du récap par défaut | État net par élément, chronologie en second onglet |
| Q3 | Intervalle exprimé en dates ou en versions | Les deux, convertis en dates |
| Q4 | Profondeur historique du MVP | À fixer selon la source retenue : tout depuis 2016, ou depuis une version charnière |
| Q5 | Qualification buff / nerf / rework | Heuristique sur le texte, contrôlée à la main ; une aide par modèle de langage reste une option à évaluer |
| Q6 | Traduction française du contenu des notes | Différée (redécidé le 2026-12-09) ; le texte anglais d'origine reste la référence affichée. Aucune source officielle : Steam ne localise que les annonces marketing, les patch notes reviennent en anglais même demandées en français. Piste envisagée : traduction automatique par le worker (14 400 lignes distinctes, 1,39 M caractères à cette date), avec le glossaire des noms français du référentiel, stockée à côté de l'original et indexée par le texte source et la langue. Affichage prévu : original par défaut, traduction à un toucher par bloc |
| Q7 | Périmètre : PTB, événements, boutique, Archives, cosmétiques | PTB visibles sur demande ; boutique et cosmétiques hors périmètre |
| Q8 | Cible bureau | Tranchée : Tauri, Windows d'abord, distribuée par les releases GitHub du dépôt ([ADR 0014](adr/0014-bureau-tauri.md)) |
| Q9 | Hébergement | VPS existant derrière l'edge partagé, à confirmer |
| Q10 | Utilisation des visuels de Behaviour dans l'application | Tranchée le 2026-12-09 : servis partout, copies dérivées versionnées sous Git LFS ([ADR 0016](adr/0016-visuels-servis.md)) |

## Feuille de route

| Étape | Livrable | Condition de sortie |
|---|---|---|
| 0. Direction artistique | Aspiration des sites de référence dans `dbd-assets`, tri, charte graphique | Charte validée |
| 1. Données | Source principale choisie, prototype d'ingestion sur trois patchs récents | Les trois patchs structurés sans perte face à la note d'origine |
| 2. Domaine et API | Schéma, ingestion complète, endpoints récap, patchs, éléments, recherche | F1 à F9 couverts côté API |
| 3. Client mobile | Écrans récap, chronologie, fiche, recherche, hors-ligne | MVP installable sur Android |
| 4. Bureau et suivi | Application de bureau, notifications de nouveau patch | — |

## Critères de succès du MVP

- Un joueur absent six mois sait en moins de cinq minutes ce qui a changé pour son rôle.
- Aucun changement de perk, de killer ou de survivant d'un patch live ne manque sur l'intervalle
  demandé, contrôlé sur trois intervalles témoins face aux notes d'origine.
- Chaque changement affiché mène à sa source en un geste.
