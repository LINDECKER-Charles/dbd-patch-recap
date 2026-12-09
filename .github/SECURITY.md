# Politique de sécurité

## Signaler une vulnérabilité

Ne publiez **jamais** une vulnérabilité dans une issue, une PR ou une discussion publique.

Signalez-la en privé par GitHub : onglet **Security** du dépôt, puis
**[Report a vulnerability](https://github.com/LINDECKER-Charles/dbd-patch-recap/security/advisories/new)**.
Seuls les mainteneurs lisent ce signalement.

Pour un traitement rapide, précisez :

- le composant visé (site, API, application de bureau, APK de test, chaîne de livraison) et sa
  version, ou le commit ;
- les étapes de reproduction et l'impact constaté ;
- une preuve de concept minimale, si vous en avez une.

## Délais

| Étape | Délai visé |
|---|---|
| Accusé de réception | 7 jours |
| Première évaluation (recevabilité, gravité) | 14 jours |
| Correctif d'une faille critique ou élevée | 30 jours, au mieux |

Le projet est maintenu sur le temps libre de ses mainteneurs : ces délais sont des objectifs, pas
des engagements contractuels. Vous serez tenu informé de l'avancement. Une fois le correctif
publié, l'avis de sécurité GitHub vous crédite, sauf si vous préférez rester anonyme.

## Versions couvertes

| Composant | Couvert |
|---|---|
| Site de production, `deadbydaylight-patch.com` | ✅ |
| API publique, `deadbydaylight-patch.com/api` | ✅ |
| Application de bureau, dernière release publiée | ✅ |
| Releases de bureau antérieures | ❌ : mettez à jour |
| Staging (`test.`), préversions `desktop-staging` et `apk-staging` | ⚠️ : recevable, traité sans délai visé |

## Périmètre

Sont recevables les failles du code de ce dépôt et de sa configuration de livraison : injection,
contournement d'authentification ou d'autorisation, exposition de secrets ou de données, XSS,
défauts de la CSP ou des en-têtes de sécurité, mise à jour du bureau détournable, etc.

Sont hors périmètre :

- les tests de déni de service et de charge, le spam et l'ingénierie sociale ;
- les services tiers : Steam, GitHub, l'hébergeur, les sources des visuels ;
- les rapports d'outils automatiques sans preuve d'exploitabilité ;
- l'absence d'un en-tête sans impact démontré.

## Règles de bonne foi

Une recherche menée de bonne foi, dans ce périmètre, ne fera l'objet d'aucune poursuite de notre
part. Cela suppose de n'accéder à aucune donnée au-delà de la preuve nécessaire, de ne dégrader
aucun service et de laisser un délai raisonnable avant toute divulgation.
