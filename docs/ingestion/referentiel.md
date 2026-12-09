# Referentiel d'elements : ce que dbd-assets permet d'amorcer

Seed : `tools/catalog/catalog.seed.json` (567 elements, 61 alias, ~700 Ko). Generateur : `tools/catalog/build_catalog_seed.py <chemin dbd-assets> [--out ...] [--previous ancien.seed.json]` (idempotent, stdlib seulement, `python -I -X utf8`), qui applique ensuite `tools/catalog/overrides.json` (corrections et ajouts, voir §3). A regenerer a chaque modification de `overrides.json`.
Etat du fonds : run du 6 decembre 2026, dernier personnage = Terrifier (24/11/2026, chapitre 47).

## 1. Sources exactes (tout vient du site officiel, `dump/sites/official/data/`)

| Donnee | Fichier | json_path |
|---|---|---|
| Fiche personnage EN (killer/survivant) | `page-data/game/characters/<slug>.json` (96 fichiers) | `result.data.pageData` : `id`, `title`, `slug`, `role`, `inclusion`, `difficulty`, `description`, `releaseDate`, `relatedChapter.{slug,chapterNumber,title}`, `powerPerks[]`, `localizations[]`, `metadata.metaTitle` |
| Pouvoir + perks EN | idem | `pageData.powerPerks[i].{id,title,content,eyebrow,thumbnail.url}` |
| Fiche personnage FR | `page-data/fr/jeu/personnages/<slug-fr>.json` (96) | meme structure ; **slugs FR differents pour 28 killers** (`le-piegeur`, `l-onryo`...) |
| Chapitres EN/FR | `shared/postsData-{en,fr}-<hash>.json` (hash change a chaque run : globber) | `chapters.edges[i].node` : `chapterNumber` (string, ex. `"5.5"`), `slug`, `title`, `releaseDate` (ISO UTC), `inclusion`, `contentOverview`, `keyart`, `logo`. Existe aussi `page-data/game/chapters/<slug>.json` (plus riche, inutile ici) |
| Royaumes/maps EN/FR | idem | `maps.edges[i].node` : `id`, `title`, `description`, `chapter[]`, `medias[]` (`url`, `alternativeText`) |
| Chemins des visuels | `../dbd-assets/index/assets.jsonl` (versionne dans le depot voisin) | cle `(famille, role, sujet, element)` ; chemin = `path` sans le prefixe `assets/` |

Appariements EN/FR (aucun ne repose sur le libelle) :
- personnages : `pageData.localizations[locale=fr].id` = `pageContext.strapiId` de la page FR (96/96 apparies, memes nombres de powerPerks, meme ordre) ;
- perks/pouvoirs FR : meme index dans `powerPerks[]` ;
- chapitres : `chapterNumber` ; royaumes : recouvrement des URL de `medias` (les ids Strapi EN/FR different, pas de `localizations`).

## 2. Couverture

| kind | seed | attendu fin 2026 | verdict |
|---|---:|---|---|
| chapter | 47 | ~47 | complet cote officiel ; numeros 2, 19, 21, 30 absents du Strapi (voir trous) |
| killer | 45 | 40+ | OK : 42 du fonds + The Shape, The Cenobite, The Good Guy (ajouts, §6.11) |
| power | 45 | 1 par killer | OK (1 pouvoir par killer, y compris The Twins, The Artist...) |
| survivor | 55 | 50+ | OK : 54 du fonds + Laurie Strode (ajout) |
| perk | 327 | 300+ | 179 survivants + 148 killers, dont 39 ajouts : 12 perks des 4 personnages ajoutes et 27 perks generales sans proprietaire (14 survivants, 13 killers, attestees par les notes Steam ; le fonds n'en a aucune liste), voir trous |
| realm | 26 | ~26-30 | 26 entrees du Strapi "Realms and Maps" (ce sont des royaumes : Coldwind Farm, Raccoon City...) |
| map | 22 | ~50 | **derive du texte alternatif des images, confiance basse** (`"confidence":"low"`), a ne pas considerer comme referentiel |

Tous les `media.*` annonces existent sur disque (0 manquant) : 300 icones de perks, 45 icones de pouvoirs, 100 portraits/rendus/fonds, 47 keyarts+logos, vues de royaumes (`media.views[]`, 3 a 8 par royaume). Les 19 ajouts sous licence ont leurs visuels officiels (§6.11) ; les 27 perks generales n'ont aucun `media` : leur icone vient de l'index des icones du jeu (§8).

Sante des champs : `nameFr` et `descriptionFr` presents a 100 % pour killer/survivor/power/perk/chapter/realm ; `chapterKey` null pour 8 personnages et leurs perks (voir plus bas) ; `releaseDate` null pour 4 royaumes.

## 3. Format du seed (v1)

```
{ "generatedFrom", "mediaRoot": "dbd-assets/assets", "format": 1, "counts": {...}, "elements": [ ... ] }
element = {
  key            "kind:slug", stable (voir regles)
  kind           chapter|realm|map|killer|power|survivor|perk
  name, nameFr   libelles officiels, sans espaces parasites ni entites HTML
  role           killer|survivor|null            (perk/power : role du proprietaire)
  ownerKey       killer:/survivor: pour perk et power ; realm: pour map ; sinon null
  chapterKey     chapter:<slug>|null             (null = jeu de base, ou royaume sans rattachement dans le Strapi)
  releaseDate    YYYY-MM-DD|null                 (perk/power = date du proprietaire ; chapitre = partie date de l'ISO UTC)
  description, descriptionFr   texte courant "fiche officielle" (voir qualite)
  aliases[]      nom reel ("Amanda Young"), nom court sans "The", nom de licence ("Freddy Krueger", "Pyramid Head")
  inclusion      baseGame|originalDLC|franchiseDLC|null   (licence = franchiseDLC)
  difficulty     killers seulement : easy|medium|hard|null
  number         chapitres : "5.5", "28.5"... (chaine, NE PAS caster en entier)
  confidence     "low" sur les map derivees seulement
  media          { icon, portrait, render, keyart, ... }  chemins relatifs a dbd-assets/assets
                 killer/survivor : portrait, render, renderAlt, background, backgroundAlt
                 power/perk : icon ; chapter : keyart, logo ; realm : views[]
  source         { id (id Strapi), slug, slugFr, file, jsonPath, position (perk), extraChapterKeys, chapterSource }
                 ajout : { id null, slug, file "tools/catalog/overrides.json", jsonPath "additions", reason }
}
```

`tools/catalog/overrides.json` (format 2) :
- `elements` : corrections de cles existantes (nom, alias, `releaseDate`) ; l'ancien nom devient un alias (`dracula`, `terrifier`, `survivor:michonne` + `Michonne Grimes`). Une `releaseDate` corrigee sur un personnage passe a son pouvoir et a ses perks (ceux qui portaient sa date d'extraction) ; une date mal formee arrete le generateur.
- `additions` : elements absents du site officiel (personnages sous licence retires de ses fiches, perks generales sans proprietaire). `kind` parmi `killer|power|survivor|perk`, `role`, `ownerKey` (pouvoir/perk), `inclusion`, et `media` (`icon`, `portrait`, `render`, `renderAlt`, `background`, `backgroundAlt`, chemins relatifs a `dbd-assets/assets`) quand le fonds tient leurs visuels ; un chemin absent du fonds arrete le generateur. Les noms sont les noms actuels : les anciens noms (`Sole Survivor`, `Save the Best for Last`, `Hex: Plaything`...) viennent des renommages annonces par les notes (alias `discovered`), pas du seed. Le generateur refuse une cle en double, un `kind` incoherent avec la cle ou un proprietaire inconnu.
Les champs `media.*` du format propose sont respectes ; les ajouts (`inclusion`, `difficulty`, `number`, `descriptionFr`, `source`, `confidence`) sont a garder ou ignorer a l'import. Aucun visuel n'est copie : seul `mediaRoot` + chemins relatifs, conformement a la regle "pas de visuel Behaviour dans le depot de l'app" (les `url` CDN d'origine ne sont pas dans le seed non plus).

## 4. Regles de slug / cle

- `slug()` = identique a `dbd_tri.slug` : NFKD, ASCII, `[^A-Za-z0-9]+` -> `-`, minuscule. Les chemins media du tri en decoulent.
- `killer:` / `survivor:` = **slug Strapi EN** (stable, independant du libelle, ex. `killer:the-skull-merchant` n'existe pas : le slug est `skull-merchant` ; `killer:the-terrifier` alors que le titre est "Terrifier"). Ne pas deduire la cle du `name`.
- `power:<slug du killer>` : un pouvoir par killer, cle independante du nom du pouvoir (renommable sans casser).
- `perk:<slug du nom EN>` : le fonds n'offre aucun autre identifiant que l'id de composant Strapi (`source.id = powerPerks:<n>`). Aucune collision aujourd'hui (288 noms uniques) ; en cas de collision le script suffixe `--<slug proprietaire>`. Un perk **renomme** change donc de cle a la regeneration : relancer avec `--previous` pour reprendre l'ancienne cle par `source.id`, et ajouter l'ancien nom en `alias` cote application.
- `chapter:<slug Strapi>` (jamais le numero, un chapitre 28.5 existe) ; `realm:<slug du titre>` ; `map:<realm>--<slug>`.
- Le **nom** d'un killer porte "The X" quand l'officiel le fait. Titres officiels du type `The Pig – Amanda Young` / `The Lich - Vecna` sont scindes (tiret cadratin ou tiret entoure d'espaces) : nom = `The Pig`, alias = `Amanda Young`. Exceptions officielles conservees : `Dracula`, `Terrifier` (alias `The Terrifier` ajoute).
- Le **pouvoir** est toujours `powerPerks[0]` d'un killer. `eyebrow` ("Power"/"Perk") est null sur les 9 fiches recentes (Dracula, Animatronic, First, Ghoul, Houndmaster, Judgment, Krasue, Slasher, Terrifier) : ne pas s'en servir (une valeur `"Power "` avec espace existe aussi). Le script verifie la regle et avertit sinon.

## 5. Qualite des descriptions

- Perks/pouvoirs : **resume marketing de 61 a 454 caracteres (moyenne ~170), sans valeurs chiffrees par palier** ("Speed up the process of breaking pallets..."). 39 perks contiennent un chiffre. Ce n'est pas le texte en jeu : il ne permet pas de verifier une valeur citee par un patch note. Ne l'utiliser que comme libelle d'aide dans la fiche element, jamais comme etat courant exact. Marquer `description` comme "resume officiel".
- Killers/survivants : biographie courte (2-4 phrases). Chapitres : pas de description (`contentOverview` conserve dans `source` : liste des contenus du DLC).
- FR : textes officiels, entites HTML (`&nbsp;`) decodees par le script. Apostrophes droites en FR, typographiques en EN.
- Le fonds est un instantane du 6/12/2026 : aucun historique, donc l'etat "courant" d'une description se re-synchronise a chaque nouveau run de `dbd_dump.py`, et les patchs doivent rester la source des changements.

## 6. Trous et anomalies a traiter

1. **Perks generales** : toutes les perks du fonds ont un proprietaire (celles apprises via la fiche personnage) ; aucune fiche officielle ne liste les perks generales. Les 27 perks generales (survivant : Dark Sense, Deja Vu, Hope, Kindred, Lightweight, No One Left Behind, Plunderer's Instinct, Premonition, Resilience, Slippery Meat, Small Game, Spine Chill, This Is Not Happening, We'll Make It ; killer : Bitter Murmur, Deerstalker, Distressing, Hex: No One Escapes Death, Hex: Thrill of the Hunt, Insidious, Iron Grasp, Scourge Hook: Monstrous Shrine, Shattered Hope, Sloppy Butcher, Spies from the Shadows, Unrelenting, Whispers) sont des `additions` : `ownerKey` null, `role` attests par une section `Survivor/Killer Perk(s)` d'une note Steam (citee dans `reason`), `inclusion = baseGame`, sans date, nom francais ni visuel. Liste etablie depuis les notes : les 25 perks deja decouvertes a la volee (cles reprises telles quelles, promues au chargement) et les 2 que la decouverte ne pouvait pas creer (*This is Not Happening*, *Sloppy Butcher*, tetes nues hors liste de perks) ; un nom sans attestation n'est pas ajoute. Une perk retiree ou renommee historiquement reste creee a la volee (`kind=perk`, `ownerKey` inconnu).
2. **Absents du fonds** : add-ons, objets, offrandes, statuts, mecaniques (HUD), cosmetiques. Le site officiel ne les publie pas. Source ulterieure : extraction depuis les patch notes eux-memes (creation a la volee d'elements `addon`/`item`/`offering`) ; le schema doit accepter des `kind` ouverts.
3. **Royaumes sans `chapterKey`** : Coldwind Farm, The MacMillan Estate, Autohaven Wreckers (jeu de base, normal) et Hartshorne Mall (evenement, pas de chapitre dans le Strapi). Freddy Fazbear's Pizza n'a pas de chapitre dans le Strapi : rattache par surcharge `REALM_CHAPTER_OVERRIDES` (-> `five-nights-at-freddys`, marque `source.chapterSource = "override"`). Royaumes a deux chapitres : Raccoon City (premier retenu, 2e dans `source.extraChapterKeys`).
4. **Maps (cartes) de jeu** : l'officiel ne donne que le royaume. Les 22 `map:` du seed sont derives du texte alt des images (`"<Royaume> Realm <Carte> Map"`), confiance basse, noms parfois incorrects (`Ironworks Misery` pour *Ironworks of Misery*, `Ironworks Coal Tower` pour *Coal Tower*) et incomplets (aucune carte pour 8 royaumes dont Gideon Meat Plant, Garden of Joy). A traiter comme suggestion ; saisie manuelle ou extraction des patch notes necessaire.
5. **Noms de royaume** : deux titres Strapi sont des slugs bruts (`forgotten-ruins`, `hartshorne-mall`), normalises en `Forgotten Ruins` / `Hartshorne Mall` par le script. `Léry's Memorial Institute` : slug `lery-s-memorial-institute`. `The Trickster’s Delusion` contient une apostrophe typographique.
6. **Chapitres** : numeros 2, 19, 21, 30 absents du Strapi. `The Trickster` et `Yun-Jin Lee` sont rattaches au chapitre 43 `All-Kill: Comeback` (date 2026-03-17), reedition du chapitre 19 *All-Kill* absent du Strapi ; leur fiche porte la date de la reedition. `overrides.json` leur redonne la sortie d'origine, **2021-03-30** (annonce Steam « The All-Kill Chapter is Now Available on Steam »), reprise par `power:the-trickster` et leurs 6 perks ; `chapterKey` reste le chapitre 43 (seul present). Controle des autres personnages : date du seed confrontee, par cle, a la premiere citation dans l'archive (chemin ou mention) ; aucun autre personnage n'est cite plus de 45 jours avant sa date, hors faux positifs de mention (`The First`, `Nemesis` : mots courants). Meme symptome (date personnage < date chapitre) pour The Huntress, The Nurse, David King (dates de personnage plus anciennes que celle du chapitre) : **`releaseDate` d'un killer/survivant n'est pas fiable comme date historique d'arrivee** ; utiliser la date du patch qui le mentionne en premier quand elle existe.
7. **Personnages sans chapitre** (`chapterKey` null) : Hillbilly, Trapper, Wraith, Claudette, Dwight, Jake, Meg et Bill (pas de `relatedChapter` dans le Strapi alors qu'il est issu d'un DLC) ; leurs perks heritent du null. Jeu de base sauf Bill.
8. **Noms reels** de killers : absents en champ structure. Recuperes seulement via le suffixe du titre (Amanda Young, Leatherface, Pyramid Head, Freddy Krueger, Sadako, Vecna) et via `metaTitle` pour 3 killers (Evan MacMillan, Max Thompson Jr., Philip Ojomo). Les autres killers n'ont leur nom reel que dans le lore en prose : non extrait.
9. **Dates a heure** : `releaseDate` chapitre est un ISO UTC a 16:00Z (ex. `2026-11-24T17:00:00Z`) ; seule la partie date est conservee, donc un chapitre dont la sortie est tard dans la journee US reste a sa date UTC.
10. **Statut "retire"/renomme** : absent (aucun historique). Les perks reworkees gardent leur nom et leur icone.
11. **Personnages sous licence absents du fonds** : The Shape, The Cenobite, The Good Guy et Laurie Strode n'ont pas de fiche dans le Strapi exporte. Ils sont ajoutes par `overrides.json` (`additions`) avec leur pouvoir et leurs perks : noms, alias (`Michael Myers`, `Pinhead`, `Chucky`...), role, proprietaire, `inclusion = franchiseDLC`, sans nom francais. Leurs visuels officiels viennent de leur derniere fiche `page-data` archivee par la Wayback Machine, telecharges du CDN officiel par `scripts/dbd_complements.py` de dbd-assets (ADR 0013) : portrait, rendu, fond, icone du pouvoir et des perks. Une perk renommee a la fin de la licence garde l'icone d'avant (`perk:keep-them-waiting` -> `save-the-best-for-last.png`). Mesure sur l'archive (parseur v4) : les 19 add-ons de The Shape ont leur killer, +134 liens de chemin et +190 mentions (The Shape, The Cenobite, leurs perks). Un element deja `discovered` en base sous la meme cle est **promu** `catalog` au chargement suivant du seed (`CatalogSeeder`), sans rejeu prealable.
    Au chargement, `CatalogSeeder` recalcule aussi `normalized_name` et `element_aliases.normalized` de toutes les lignes avec le `NameNormalizer` courant (un changement de normalisation ne demande pas de migration) ; deux alias d'un meme element devenus identiques sont fusionnes (l'alias `catalog` puis le plus ancien est garde).
12. **Add-ons et objets decouverts** (parseur v5, archive de 235 notes) : add-ons crees a la volee depuis les notes rattachees, dont 25 sans proprietaire (ligne `Nom: ...` hors section de killer) et 5 add-ons de `item:fog-vial` ; tout add-on, objet, perk ou pouvoir decouvert a un role (`survivor` sous un titre d'objets de survivant). Un add-on decouvert sous un titre `The X's Add-Ons` ou sous la section d'un killer porte ce killer en `ownerKey` ; un add-on decouvert sans proprietaire puis retrouve sous la section de son killer **adopte** ce killer ; un add-on `survivor` n'est jamais adopte par un killer. Sous un titre d'objets de survivant (`Toolbox Add-On Updates`, `Survivor Items`...), un killer reste dans le chemin par une hierarchie mal fermee n'est pas proprietaire. Les objets de pouvoir (`Special Items: Toys` de The Terrifier, `Hand/Eye of Vecna`) sont des `item` au proprietaire killer et au role `killer` ; un objet hors section de killer (`Fog Vial`) reste un objet de survivant. Elements decouverts sur l'archive : 350 avant cette passe, 331 apres (perk 41 -> 25, killer 1 -> 0, survivor 1 -> 0, add-on 298 -> 297, item 9), 0 doublon de forme lache restant.
13. **Doublons d'ecriture** : un nom resout d'abord exactement (avec et sans `The`), puis sous une forme lache qui ignore le prefixe de famille (`Hex:`, `Boon:`, `Scourge Hook:`, `Invocation:`, `Teamwork:`) et les espaces (`Bloodrush` = `Blood Rush`) ; `&` se lit `and` dans la normalisation (`Barbecue & Chili` = `Barbecue and Chili`). Les formes laches du seed ne creent aucune ambiguite (test `Loose_names_add_no_ambiguity_between_catalog_elements`) ; seul `Nemesis` (killer et perk) partage un nom exact, departage par le type attendu.

## 7. Recommandations pour le schema

- Table `element(key PK, kind, name, name_fr, role, owner_key, chapter_key, release_date, description, description_fr, inclusion, difficulty, number, confidence, source_id)` + `element_alias(element_key, alias, lang)` + `element_media(element_key, slot, relative_path)`. `kind` en texte ouvert (add-on, objet, offrande a venir), pas d'enum ferme.
- Cle logique = `key` (immuable une fois en base) ; ne jamais la recalculer depuis le nom. L'import du seed est un upsert par `key`, repasse par `source.id` quand un nom change.
- Moteur de recherche : indexer `name`, `nameFr`, `aliases` (sans accents, sans "The ").
- `mediaRoot` configurable cote deploiement ; l'API sert des chemins relatifs, le front les resout. Les visuels Behaviour ne sont pas versionnes dans le depot de l'app.

## 8. Index des icones du jeu

`tools/catalog/icons.seed.json` (format 1, ~270 Ko, embarque dans l'API) : icones de perks, add-ons, objets et offrandes extraites des fichiers du jeu, chemins relatifs a `dbd-assets/assets/20-icones-jeu/`. Generateur : `tools/catalog/build_icon_index.py <chemin dbd-assets>` (stdlib, `python -I -X utf8`), qui lit les lignes `jeu` de `dbd-assets/index/complements.jsonl` (`scripts/dbd_complements.py`, depot `IIInitiationnn/BloodEmporium` a un commit fige, ADR 0013). A regenerer apres chaque relance de ce script.

```
{ "format": 1, "generatedFrom", "mediaRoot", "counts", "icons": [ { kind, name, role, ownerKey, path } ] }
```

- `kind` : `perk`, `addon`, `item` (une *mystery box* est un objet), `offering`. Le contenu jamais sorti (categorie `unused` du jeu) est ecarte.
- `name` : nom du jeu. Un nom double `Ancien / Nouveau` donne une entree par nom ; l'icone alternative du jeu va au nom qu'elle porte (`Save the Best for Last` -> `iconPerks_saveTheBestForLast.png`, `Toy With Them` -> `T_UI_iconsPerks_ToyWithThem.png`). Les noms du depot ne font pas foi (il ignore *Keep Them Waiting*) : ils ne servent qu'a apparier une icone.
- `ownerKey` : `killer:<slug>` du referentiel pour un add-on de tueur. La categorie du jeu (`myers`, `dark lord`...) est appariee par son alias (`Shape`) ou par le nom reel (`Dracula`) aux noms et alias des killers du seed ; une categorie inconnue arrete le generateur. Sinon `null`.
- `role` : `killer`, `survivor`, ou `null` (categories `universal` et `retired`).

L'appariement a un element (base de developpement du 9 decembre 2026 : 27 perks generales sur 27, 346 add-ons sur 357) est fait par l'API (`GameIconIndex`, regle Icone de docs/api.md), pas par le generateur.
