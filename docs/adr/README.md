# Décisions d'architecture

Une décision par fichier : contexte, décision, conséquences. Elles tranchent les questions
ouvertes du [cadrage](../cadrage.md#questions-ouvertes) par les propositions qui y figuraient,
étayées par l'analyse du corpus Steam réel (décembre 2026).

| # | Décision | Question |
|---|---|---|
| [0001](0001-source-steam-et-plancher.md) | Steam seule source, plancher de couverture 6.0.1 | Q1, Q4 |
| [0002](0002-intervalle.md) | Intervalle en dates civiles UTC, bornes incluses ; version convertie en date | Q3 |
| [0003](0003-unite-de-changement.md) | Le bloc d'élément est l'unité de changement ; élément = chemin | — |
| [0004](0004-nature-des-changements.md) | Nature par règles mesurées ; buff et nerf jamais déduits | Q5 |
| [0005](0005-ptb.md) | PTB, PTB-to-Live et deltas PTB hors du récap | Q7 |
| [0006](0006-etat-net.md) | État net fondé sur les seuls textes complets | Q2 |
| [0007](0007-visuels.md) | Visuels de Behaviour hors dépôt, servis en développement seulement (remplacée par 0016) | Q10 |
| [0008](0008-client.md) | Récap chargé en une fois, filtré côté client, cache hors ligne | Q2, Q8 |
| [0009](0009-hebergement.md) | VPS partagé derrière l'edge d'infra-vps, livraison build-once | Q9 |
| [0010](0010-langues.md) | Interface FR/EN, contenu en anglais d'origine | Q6 |
| [0011](0011-icones.md) | Une icône pour tout : image représentative, sinon pictogramme maison | Q10 |
| [0012](0012-parcours-recap.md) | Récap en trois temps : période, filtres, chronologie ; filtres rouverts en feuille | — |
| [0013](0013-icones-du-jeu.md) | Vraies icônes : fiches officielles archivées et icônes extraites du jeu | Q10 |
| [0014](0014-bureau-tauri.md) | Application de bureau Tauri, distribuée par les releases du dépôt | Q8 |
| [0015](0015-android-de-test.md) | APK Android de test, canal staging seulement, en préversion du dépôt | — |
| [0016](0016-visuels-servis.md) | Visuels servis partout, copies dérivées versionnées sous Git LFS | Q10 |
