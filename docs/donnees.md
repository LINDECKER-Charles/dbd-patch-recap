# Données : archive, analyse, schéma

Comment une annonce Steam devient des changements interrogeables. Les règles détaillées du
parseur sont dans [ingestion/parseur-steam.md](ingestion/parseur-steam.md), celles du référentiel
d'éléments dans [ingestion/referentiel.md](ingestion/referentiel.md).

## Chaîne

```
Steam ISteamNews ──► collecte ──► source_notes (brut immuable, haché)
                                     │
                                     ▼
                     identification du titre (version, canal, type, nom)
                                     │
                                     ▼
                     analyse BBCode ──► arbre sections / lignes
                                     │
                                     ▼
   référentiel ──►   rôle, catégorie, nature, rattachement aux éléments, états complets
   (seed + découverts)               │
                                     ▼
                     patches, sections, change_blocks, change_lines, block_elements, element_states
```

- **Collecte** (`DbdPatchRecap.Worker`) : toutes les heures, l'API publique
  `ISteamNews/GetNewsForApp/v2` (app `381210`, flux `steam_community_announcements`). Tant que
  l'archive ne remonte pas à la plus ancienne annonce du flux (2016-02-04) : tout l'historique, par
  pages (`enddate`), refusé s'il n'y remonte pas. Ensuite les 100 dernières annonces. Fraîcheur
  visée : moins de 24 h (cadrage).
- **Archive** : chaque annonce est stockée telle que reçue, avec l'empreinte SHA-256 de son contenu
  et celle de sa révision (titre et contenu : `revision_sha256`, ajoutée et rétro-remplie par la
  migration `RevisionFingerprint`, `NOT NULL` ensuite). Une annonce dont le titre ou le contenu
  change sur Steam donne une nouvelle révision ; aucune n'est supprimée.
- **Analyse** : déterministe et versionnée (`parser_version`, version courante des règles :
  `NoteParser.CurrentVersion`, 6). Une évolution des règles rejoue toute l'archive sans
  retélécharger (`reparse`). Archive et rejeu d'une exécution sont validés en **une seule
  transaction**, sous un verrou consultatif : un rejeu est atomique, les lecteurs voient l'état
  précédent jusqu'à sa validation (voir [ingestion/exploitation.md](ingestion/exploitation.md)).
- **Référentiel** : amorcé par `catalog.seed.json` (généré depuis le fonds `dbd-assets`, noms,
  métadonnées et chemins de visuels, aucune image), complété par les éléments découverts dans les notes
  (add-ons, objets, offrandes, perks génériques, absents du fonds). Les découvertes sont un
  résultat d'analyse : chaque rejeu repart du seed seul (éléments `catalog` et leurs alias),
  recalcule les alias `discovered`, puis supprime les éléments découverts qu'aucun bloc, état ni
  élément ne rattache plus (un killer après ses add-ons). Corriger une règle de découverte puis
  rejouer retire donc la découverte erronée. Inversement, un élément `discovered` dont la clé
  entre ensuite dans le seed est **promu** par `seed-catalog` : même clé, même `id`, `origin`
  devient `catalog` et il prend les données du seed (nom, propriétaire, alias, visuels).

## Schéma (PostgreSQL 18, schéma `public`)

Extensions : `pg_trgm`, `unaccent`. Noms de tables et de colonnes en `snake_case`.

| Table | Rôle | Colonnes clés |
|---|---|---|
| `source_notes` | Brut immuable | `id`, `source` (`steam`), `external_id` (gid), `title`, `url`, `published_at`, `fetched_at`, `content`, `content_sha256`, `revision_sha256` (SHA-256 du titre, d'un saut de ligne et du contenu), `tags`, `superseded_by_id` ; unique (`source`, `external_id`, `revision_sha256`) |
| `source_note_aliases` | Doublons Steam écartés (`auto_migrated`) | `source_note_id`, `external_id` |
| `patches` | Une version publiée par canal | `id`, `slug` (`10.3.0`, `10.3.0-ptb`), `version`, `version_sort` (entiers comparables), `channel`, `type`, `name`, `chapter_number`, `released_on` (date UTC de la note principale), `complete`, `parser_version`, `parsed_at` ; unique (`version`, `channel`) |
| `patch_notes` | Notes d'un patch | `patch_id`, `source_note_id`, `kind` (`main`, `hotfix`, `ptb-to-live`, `release-info`) |
| `sections` | Titres d'une note | `id`, `patch_id`, `source_note_id`, `parent_id`, `ordinal`, `label`, `path` (`text[]`), `role`, `category`, `topic` |
| `change_blocks` | Unité de changement : un bloc d'élément ou une ligne isolée | `id`, `patch_id`, `source_note_id`, `section_id`, `ordinal`, `role`, `category`, `topic`, `natures` (`text[]`), `nature_rules` (`text[]`), `nature_suggestion`, `deferred`, `full_text` (le bloc redonne l'état complet de son élément, règle de production ci-dessous), `search_text`, `search_vector` (`tsvector` anglais, généré) |
| `change_lines` | Lignes d'un bloc | `block_id`, `ordinal`, `depth`, `text`, `status`, `previous_value`, `dev_note`, `heading` |
| `block_elements` | Rattachement bloc → éléments | `block_id`, `element_id`, `position`, `link` (`path` ou `mention`), `rule` |
| `elements` | Référentiel | `id`, `key` (unique, immuable), `kind`, `slug`, `name`, `name_fr`, `role`, `owner_id`, `chapter_key`, `release_date`, `summary_en`, `summary_fr`, `inclusion`, `media` (`jsonb`, chemins relatifs), `origin` (`catalog` : seed ; `discovered` : résultat d'analyse, recalculé à chaque rejeu ; passe de `discovered` à `catalog` quand sa clé entre dans le seed) |
| `element_aliases` | Anciens noms et variantes | `element_id`, `alias`, `normalized`, `until_patch_id`, `source` (`catalog` : seed ; `discovered` : renommage relevé, recalculé à chaque rejeu ; `french` : nom français officiel du seed, `name_fr` quand il diffère du nom et des autres alias, tenu par `seed-catalog`, pour la recherche seulement : ni ancien nom, ni ancien slug, ni lu par l'analyse) ; index trigramme sur `normalized` |
| `element_states` | Textes complets d'un élément à une version | `element_id`, `patch_id`, `block_id`, `lines` (`jsonb`) |
| `ingestion_runs` | Journal des collectes | `id`, `kind`, `started_at`, `finished_at`, `status` (`running`, `ok`, `failed`), `fetched`, `new_notes`, `parsed_notes`, `changed_data` (posé dans la transaction qui change la base ; le plus grand `id` à vrai est la version des données), `error` |

Index : `patches (channel, released_on)`, `change_blocks (patch_id, role)`,
`block_elements (element_id)`, GIN sur `change_blocks.search_vector`, GIN trigramme sur
`elements.name` normalisé et `element_aliases.normalized`.

## Règles qui comptent pour le produit

- **Plancher de couverture** : `6.0.1` (16 juin 2022). Avant, Steam ne porte que des résumés ;
  ces patchs sont archivés et listés avec `complete = false`. Trou connu après le plancher :
  `9.3.1`. Valeurs en configuration (`Coverage__FloorVersion`, `Coverage__KnownGaps`).
- **Date d'un patch** : date UTC de publication de sa note principale. Une version se convertit
  en cette date ; un intervalle est fermé aux deux bornes.
- **PTB** : canal `ptb`, exclu du récap par défaut. Les annonces PTB-to-Live sont rattachées au
  patch live `X.Y.0` publié le même jour ou après, en `ptb-to-live`, et exclues du récap. Les
  sections « Changes from PTB » d'une note live ont le rôle `ptb-delta`, et ses « Fixes from PTB »
  (y compris un second `Bug Fixes` placé après le marqueur) le rôle `ptb-fix` : exclues du récap et
  de l'état net ([ADR 0005](adr/0005-ptb.md)).
- **Nature** : attribuée par règles dont la précision a été mesurée ; `buff` et `nerf` ne sont
  jamais déduits (`nature_suggestion` garde la proposition, non affichée).
- **État complet** (`full_text`, `element_states`) : un bloc `change` d'un perk, d'un pouvoir,
  d'un add-on, d'un objet ou d'une offrande enregistre le texte entier de son élément, **seulement**
  si ses lignes source passent les gardes de `FullTextRules` : pas de journal de modifications
  (`Increased …`, `Removed …`, valeur remplacée), un seul élément nommé, changement différé
  (`WILL BE IMPLEMENTED IN …`) écarté. Cas retenus : annonce ou refonte ; bloc mixte (lignes
  marquées et de contexte) ; bloc entièrement marqué d'au moins deux lignes et pas plus court que
  le dernier état live connu ; réécriture sans marqueur sous le seul nom de l'élément. Un bloc
  qui ne passe pas reste un changement ordinaire, sans état. L'état net d'un élément s'appuie
  uniquement sur ces textes, et un texte n'est servi que tant qu'aucun changement postérieur de
  l'élément ne le périme ([ADR 0006](adr/0006-etat-net.md), [api.md](api.md)).
