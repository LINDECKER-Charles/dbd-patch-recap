# 0012 — Parcours du récap : période, filtres, puis chronologie

## Contexte

L'écran Récap montrait, sous l'en-tête, le sélecteur de rôle, la galerie de filtres (portraits et
icônes), les puces de nature et une rangée « Plus de filtres » pour les catégories, puis les
résultats en vue état net (proposition du cadrage, UC1). Choisir une période menait droit à cette
page, où filtres et résultats se disputaient la hauteur.

Le 2026-12-09, l'utilisateur demande un parcours en trois temps : choisir une période, dire ce
qu'il veut voir sur une page de filtres, puis lire une chronologie de ce qui a changé ; les
filtres se rouvrent depuis les résultats, dans une modale.

## Décision

- **Étape des filtres** : une période choisie (formulaire d'accueil ou feuille « Changer la
  période ») mène à l'étape « Que voulez-vous voir ? ». Elle porte, dans l'ordre, le rôle, la
  galerie de filtres, les natures (avec la bascule PTB) et les catégories, sans repli, puis
  l'action principale « Voir les N changements ». L'étape vit dans l'URL (`etape=filtres`) ; un
  lien sans étape (partagé, d'une fiche, relance d'office depuis la dernière partie) mène droit
  aux résultats.
- **Chronologie par défaut** : les résultats s'ouvrent en vue chronologique (F3), groupés par
  patch dans l'ordre de sortie. La vue état net (F2) reste à un geste ; seule elle s'écrit dans
  l'URL (`vue=net`).
- **Feuille « Filtres »** : sur les résultats, une barre donne le compte, nomme les filtres
  actifs et porte « Tout effacer » et le bouton « Filtres » (pastille du nombre de filtres actifs).
  Ce bouton ouvre le même panneau dans une feuille pleine hauteur, à la largeur de la colonne de
  lecture, dont le pied garde l'action « Voir les N changements ».
- **Application au geste** : à l'étape comme dans la feuille, chaque choix s'écrit dans l'URL
  aussitôt ; aucun brouillon à valider ou à perdre. Les résultats derrière la feuille sont déjà
  à jour quand elle se ferme.

## Conséquences

- La galerie n'est plus affichée sur la page des résultats : elle vit à l'étape des filtres et
  dans la feuille. Cette décision remplace la règle « galerie toujours sur la page, jamais dans
  une modale » suivie jusqu'ici.
- Un écran et une feuille partagent un seul panneau (gabarit de la page) : un filtre ajouté
  l'est aux deux endroits.
- Les liens partagés avant ce changement sans `vue` s'ouvrent désormais en vue chronologique ;
  `vue=chrono` reste lu.
- Une feuille qui défile s'écarte de la règle d'ergonomie « tâche longue : une page, pas une
  modale ». L'écart est voulu : la page existe (l'étape), la feuille ne sert qu'à retoucher la
  sélection depuis les résultats.
