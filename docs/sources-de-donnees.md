# Sources de données

État relevé le 6 décembre 2026. C'est le risque produit n°1 : l'application ne vaut que par la
complétude et la fiabilité de ses notes de patch.

## Contexte

Les patch notes officielles étaient publiées sur les forums de Behaviour
(`forums.bhvr.com`, catégorie *Patch Notes*). Behaviour a fermé ces forums fin octobre 2026 ;
ils répondent `503 Maintenance` au 6 décembre. L'annonce de fermeture renvoie la communauté
vers le Discord officiel, les discussions Steam et le subreddit, sans dire où vivent désormais
les patch notes. En pratique, Behaviour les publie dans les annonces Steam.

## Inventaire

| Source | Nature | Accès | Couverture | Statut |
|---|---|---|---|---|
| Annonces Steam (app `381210`) | Officielle | API `ISteamNews/GetNewsForApp/v2`, flux `steam_community_announcements`, JSON, corps en BBCode | 2016 → aujourd'hui, toutes natures d'annonces confondues (promotions, streams, patchs) | **Vivante**. Dernières notes vues : `10.3.1 \| Bugfix Patch` (1er déc. 2026), `10.3.0 \| Terrifier Patch Notes` (24 nov.), `PTB-to-Live Update`, `10.2.2b Backend Patch` |
| Forums Behaviour | Officielle | HTML | 2016 → oct. 2026 | **Fermée**. Restent la Wayback Machine et un miroir communautaire non officiel (DeadByQueue) |
| Wiki DBD (`deadbydaylight.wiki.gg`) | Communautaire, reconnue et soutenue par Behaviour | Pages `Patch Notes X.Y.X` par version | 2016 → aujourd'hui, avec un délai : la page 10.3.X indiquait encore la sortie live « TBA » | Vivante. Contraintes ci-dessous |
| Site officiel (`deadbydaylight.com`) | Officielle | Gatsby + Strapi : chaque page expose `page-data/<chemin>/page-data.json` | Actualités, *developer updates*, chapitres, personnages, maps ; pas de patch notes systématiques | Vivante. Référentiel d'éléments et visuels officiels |
| `dbd.tricky.lol/api` | Communautaire, non officielle | JSON (`/api/versions`, perks, personnages, add-ons, objets, offrandes, maps) | État courant du jeu, versionné (10.3.0) ; pas d'historique de changements | Vivante. Conditions d'usage non trouvées |
| `patched.gg` | Agrégateur tiers | HTML | Notes récentes, PTB et live | Vivante. Secours seulement |
| SteamDB | Tiers | HTML | Historique des builds (dépôts), pas le texte des changements | Datation des builds seulement |

## Contraintes par source

- **Steam** : l'API est publique et faite pour cet usage. Le corps est en BBCode ; les titres
  suivent le motif `<version> | <libellé>`, ce qui facilite l'identification. Avant 2020, les
  notes y sont parfois résumées (« Release information ») : la complétude historique reste à
  mesurer.
- **Wiki** : contenu sous licence CC BY-NC-SA 3.0, qui impose attribution, usage non commercial
  et partage à l'identique des données dérivées. Son `robots.txt` autorise les pages `/wiki/`
  aux robots génériques mais interdit `api.php`, `index.php` et les pages `File:`, et signale
  `ai-train=no`. Une reprise du wiki doit respecter ces règles, ou passer par une demande
  d'export auprès de ses administrateurs.
- **Site officiel** : `robots.txt` ouvert. Les textes et visuels restent la propriété de
  Behaviour Interactive ; l'application les sert sous forme de copies dérivées (Q10 tranchée,
  [ADR 0016](adr/0016-visuels-servis.md)).

## Recommandation

1. **Source principale, à partir de maintenant** : annonces Steam. Officielle, vivante,
   interrogeable par API, avec un motif de titre exploitable.
2. **Historique** : Steam d'abord, puis comblement des trous par le wiki (dans le cadre de sa
   licence et de son `robots.txt`) et par les archives Wayback des forums. Chaque changement
   garde la trace de sa source.
3. **Référentiel des éléments du jeu** (noms, rôles, icônes, date d'arrivée) : site officiel
   (`page-data` Strapi) recoupé avec `dbd.tricky.lol`.
4. **À mesurer avant de figer la profondeur historique (Q4)** : proportion de versions live
   2016–2026 présentes sur Steam avec leurs notes complètes.
