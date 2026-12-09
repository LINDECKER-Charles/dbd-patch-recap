#!/usr/bin/env python3
"""
build_catalog_seed.py - amorce le referentiel d'elements de DBD Patch Recap a partir de dbd-assets.

Sources (site officiel deadbydaylight.com, page-data Gatsby/Strapi) :
  dump/sites/official/data/page-data/game/characters/<slug>.json      fiche EN (killers, survivants, powerPerks)
  dump/sites/official/data/page-data/fr/jeu/personnages/<slug-fr>.json fiche FR (appariee via localizations)
  dump/sites/official/data/shared/postsData-{en,fr}-*.json             chapters + maps (royaumes)
  index/assets.jsonl                                                   chemins des visuels tries

Usage : python -I -X utf8 build_catalog_seed.py <chemin dbd-assets> [--out catalog.seed.json]
                                                [--previous ancien.seed.json] [--overrides overrides.json]

--overrides : corrections manuelles appliquees apres extraction ; par defaut overrides.json a cote du script.
              elements : nom, alias et date de sortie par cle (une cle absente de l'extraction est une erreur ;
              la date corrigee d'un personnage passe a son pouvoir et a ses perks) ;
              additions : elements absents du site officiel (licences sans fiche, perks generales), noms et
              metadonnees, plus media quand le fonds tient leurs visuels (scripts/dbd_complements.py de dbd-assets) ;
              une cle deja extraite, un proprietaire inconnu ou un media absent du fonds est une erreur.

--previous : conserve les cles deja attribuees (apparie par source.id Strapi) si un nom a change.
Les chemins media sont RELATIFS a <dbd-assets>/assets ; aucun visuel n'est copie.
"""
from __future__ import annotations

import argparse
import glob
import html
import json
import re
import sys
import unicodedata
from collections import Counter, defaultdict
from datetime import date
from pathlib import Path

# Rattachements de royaume -> chapitre absents du Strapi (chapter: []). Verifies sur le slug du chapitre.
REALM_CHAPTER_OVERRIDES = {"freddy-fazbear-s-pizza": "five-nights-at-freddys"}


def slug(text: str) -> str:
    """Meme regle que dbd_tri.slug : NFKD ascii, [^a-z0-9]+ -> '-'."""
    text = unicodedata.normalize("NFKD", text).encode("ascii", "ignore").decode()
    return re.sub(r"[^A-Za-z0-9]+", "-", text).strip("-").lower() or "sans-nom"


def clean(text: str | None) -> str | None:
    if text is None:
        return None
    text = html.unescape(text).replace(" ", " ").replace(" ", " ")
    text = re.sub(r"[ \t]+\n", "\n", text)
    text = re.sub(r"[ \t]{2,}", " ", text).strip()
    return text or None


def load(path: Path) -> dict:
    return json.loads(path.read_text(encoding="utf-8"))


def page_data(path: Path) -> tuple[dict, dict]:
    res = load(path)["result"]
    return res["data"]["pageData"], res["pageContext"]


def date_of(value: str | None) -> str | None:
    return value[:10] if value else None


def first_glob(pattern: str) -> Path:
    found = sorted(glob.glob(pattern))
    if not found:
        sys.exit(f"introuvable : {pattern}")
    return Path(found[0])


def split_title(title: str) -> tuple[str, list[str]]:
    """'The Pig – Amanda Young' -> ('The Pig', ['Amanda Young']) ; 'The Lich - Vecna' idem."""
    parts = [p.strip() for p in re.split(r"\s+[–—-]\s+", clean(title) or "")]
    return parts[0], [p for p in parts[1:] if p]


def real_name_from_meta(meta_title: str | None, names: set[str]) -> str | None:
    """metaTitle 'The Trapper | Evan MacMillan | Weapon, Perks...' : 2e segment si c'est un nom propre."""
    if not meta_title:
        return None
    segs = [s.strip() for s in meta_title.split("|")]
    if len(segs) < 3:
        return None
    cand = segs[1]
    # motif fiable : "<Nom du killer> | <Nom reel> | <Weapon/Guide/Perks...>"
    if segs[0] not in names or cand in names or not re.search(r"perks|guide|weapon", segs[2], re.I):
        return None
    return cand


class Media:
    """Resolution des visuels via index/assets.jsonl, chemins relatifs a dbd-assets/assets."""

    def __init__(self, root: Path):
        self.root = root
        rows = [json.loads(l) for l in (root / "index" / "assets.jsonl").read_text(encoding="utf-8").splitlines() if l.strip()]
        self.perk = {}      # (role, sujet, element) -> row  (famille 04 et 05)
        self.char = defaultdict(dict)  # (role, sujet) -> {nom stem: row}
        self.chap = defaultdict(dict)  # sous_dossier -> {stem: row}
        self.map = defaultdict(list)   # sous_dossier -> [rows vue-NN]
        for r in rows:
            fam = r["famille"]
            if fam in ("04-perks", "05-pouvoirs"):
                self.perk[(fam, r["role"], r["sujet"], r["element"])] = r
            elif fam == "03-personnages":
                self.char[(r["role"], r["sujet"])][Path(r["nom"]).stem] = r
            elif fam == "07-chapitres":
                self.chap[r["sous_dossier"]][Path(r["nom"]).stem] = r
            elif fam == "06-maps":
                self.map[r["sous_dossier"]].append(r)
        self.missing: list[str] = []

    def rel(self, row: dict | None, what: str = "") -> str | None:
        if not row:
            if what:
                self.missing.append(what)
            return None
        rel = row["path"].removeprefix("assets/")
        if not (self.root / "assets" / rel).is_file():
            self.missing.append(f"fichier absent : {rel}")
            return None
        return rel


ADDITION_KINDS = ("killer", "power", "survivor", "perk")
NO_MEDIA = {"icon": None, "portrait": None, "render": None, "keyart": None}
ADDITION_MEDIA_SLOTS = {"icon", "portrait", "render", "renderAlt", "background", "backgroundAlt"}


def addition_media(item: dict, root: Path) -> dict:
    """Visuels d'un ajout : chemins relatifs a <dbd-assets>/assets, que le fonds doit tenir (scripts/dbd_complements.py)."""
    media = item.get("media") or {}
    for slot, rel in media.items():
        if slot not in ADDITION_MEDIA_SLOTS:
            sys.exit(f"addition {item['key']} : media.{slot} non pris en charge ({sorted(ADDITION_MEDIA_SLOTS)})")
        if not isinstance(rel, str) or rel.startswith(("/", "assets/")) or ".." in Path(rel).parts:
            sys.exit(f"addition {item['key']} : media.{slot} doit etre un chemin relatif a dbd-assets/assets ({rel!r})")
        if not (root / "assets" / rel).is_file():
            sys.exit(f"addition {item['key']} : media.{slot} absent du fonds ({rel}) ; lancer scripts/dbd_complements.py")
    return NO_MEDIA | media


def apply_additions(elements: list[dict], path: Path, root: Path) -> None:
    """Ajoute les elements absents du fonds (personnages sous licence sans fiche officielle, perks generales sans
    proprietaire) : noms, role, proprietaire, et visuels quand le fonds les tient."""
    if not path.exists():
        return
    additions = load(path).get("additions", [])
    keys = {e["key"] for e in elements}
    for item in additions:
        key, kind = item["key"], item["kind"]
        if kind not in ADDITION_KINDS or not key.startswith(kind + ":"):
            sys.exit(f"addition {key} : type {kind} non pris en charge ou incoherent avec la cle")
        if key in keys:
            sys.exit(f"addition {key} : cle deja presente dans l'extraction, la corriger par 'elements'")
        keys.add(key)
    for item in additions:
        owner = item.get("ownerKey")
        if owner is not None and owner not in keys:
            sys.exit(f"addition {item['key']} : proprietaire {owner} inconnu")
        elements.append({
            "key": item["key"], "kind": item["kind"], "name": item["name"], "nameFr": item.get("nameFr"),
            "role": item.get("role"), "ownerKey": owner, "chapterKey": item.get("chapterKey"),
            "releaseDate": item.get("releaseDate"), "description": None, "descriptionFr": None,
            "aliases": [a for a in dict.fromkeys(item.get("aliases", [])) if a != item["name"]],
            "inclusion": item.get("inclusion"),
            "media": addition_media(item, root),
            "source": {"id": None, "slug": item["key"].split(":", 1)[1], "file": "tools/catalog/overrides.json",
                       "jsonPath": "additions", "reason": item.get("reason")},
        })
        print("addition:", item["key"], "->", item["name"])


def redate(elements: list[dict], owner: dict, release_date: str) -> None:
    """Date de sortie d'origine d'un personnage dont la fiche porte celle d'une reedition : son pouvoir et ses perks,
    dates sur lui a l'extraction, la suivent."""
    try:
        date.fromisoformat(release_date)
    except ValueError:
        sys.exit(f"override {owner['key']} : releaseDate {release_date!r} n'est pas une date AAAA-MM-JJ")
    previous = owner["releaseDate"]
    for element in elements:
        if element is owner or (element.get("ownerKey") == owner["key"] and element["releaseDate"] == previous):
            element["releaseDate"] = release_date


def apply_overrides(elements: list[dict], path: Path) -> None:
    """Renomme, complete les alias et corrige la date de sortie par cle ; l'ancien nom reste un alias (rattachement
    des anciennes notes)."""
    if not path.exists():
        return
    overrides = load(path)["elements"]
    by_key = {e["key"]: e for e in elements}
    unknown = sorted(set(overrides) - set(by_key))
    if unknown:
        sys.exit(f"overrides inconnus de l'extraction : {unknown}")
    for key, change in overrides.items():
        element = by_key[key]
        name = change.get("name", element["name"])
        aliases = [element["name"], *element["aliases"], *change.get("aliases", [])]
        element["name"] = name
        element["aliases"] = [a for a in dict.fromkeys(aliases) if a != name]
        if "releaseDate" in change:
            redate(elements, element, change["releaseDate"])
        print("override:", key, "->", name, element["aliases"], element["releaseDate"])


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("assets_repo", type=Path)
    ap.add_argument("--out", type=Path, default=Path(__file__).resolve().parent / "catalog.seed.json")
    ap.add_argument("--overrides", type=Path, default=Path(__file__).resolve().parent / "overrides.json")
    ap.add_argument("--previous", type=Path)
    args = ap.parse_args()

    root = args.assets_repo.resolve()
    data = root / "dump" / "sites" / "official" / "data"
    media = Media(root)
    prev_keys: dict[str, str] = {}
    if args.previous and args.previous.is_file():
        for e in load(args.previous)["elements"]:
            if e.get("source", {}).get("id"):
                prev_keys[f"{e['kind']}|{e['source']['id']}"] = e["key"]

    elements: list[dict] = []
    keys_seen: dict[str, dict] = {}

    def add(el: dict) -> dict:
        sid = el["source"].get("id")
        prev = prev_keys.get(f"{el['kind']}|{sid}") if sid else None
        if prev:
            el["key"] = prev
        base = el["key"]
        if base in keys_seen:  # collision : suffixe par le proprietaire
            el["key"] = f"{base}--{el['ownerKey'].split(':', 1)[1]}" if el.get("ownerKey") else f"{base}--2"
        keys_seen[el["key"]] = el
        elements.append(el)
        return el

    # ---------------- chapitres ----------------
    posts_en = load(first_glob(str(data / "shared" / "postsData-en-*.json")))
    posts_fr = load(first_glob(str(data / "shared" / "postsData-fr-*.json")))
    fr_chap = {e["node"]["chapterNumber"]: e["node"] for e in posts_fr["chapters"]["edges"]}
    chapter_by_slug: dict[str, dict] = {}
    for i, edge in enumerate(posts_en["chapters"]["edges"]):
        n = edge["node"]
        f = fr_chap.get(n["chapterNumber"], {})
        num = n["chapterNumber"]
        folder = f"{num.zfill(2) if '.' not in num else num.zfill(4)}-{n['slug']}"
        folder = next((d for d in media.chap if d.split("-", 1)[0].lstrip("0") == num.lstrip("0") and d.endswith(n["slug"])), folder)
        files = media.chap.get(folder, {})
        el = add({
            "key": f"chapter:{n['slug']}", "kind": "chapter", "name": clean(n["title"]), "nameFr": clean(f.get("title")),
            "role": None, "ownerKey": None, "chapterKey": None,
            "releaseDate": date_of(n["releaseDate"]), "description": None, "descriptionFr": None,
            "aliases": [], "inclusion": n["inclusion"], "number": num,
            "media": {"icon": None, "portrait": None, "render": None,
                      "keyart": media.rel(files.get("keyart"), f"chapitre {n['slug']} keyart"),
                      "logo": media.rel(files.get("logo"), f"chapitre {n['slug']} logo")},
            "source": {"id": n["id"], "slug": n["slug"], "slugFr": f.get("slug"),
                       "file": "dump/sites/official/data/shared/postsData-en-*.json",
                       "jsonPath": f"chapters.edges[{i}].node"},
        })
        # liste des contenus annonces (texte brut du Strapi), utile pour controle croise
        el["source"]["contentOverview"] = clean(n.get("contentOverview"))
        chapter_by_slug[n["slug"]] = el

    # ---------------- personnages, pouvoirs, perks ----------------
    fr_pages = {}
    for f in glob.glob(str(data / "page-data" / "fr" / "jeu" / "personnages" / "*.json")):
        p, ctx = page_data(Path(f))
        fr_pages[ctx["strapiId"]] = (p, Path(f).name)

    en_files = sorted(glob.glob(str(data / "page-data" / "game" / "characters" / "*.json")))
    for f in en_files:
        p, ctx = page_data(Path(f))
        fr_id = next((x["id"] for x in p["localizations"] if x["locale"] == "fr"), None)
        fp, fr_file = fr_pages.get(fr_id, (None, None))
        role = p["role"]
        name, extra = split_title(p["title"])
        fr_name, fr_extra = split_title(fp["title"]) if fp else (None, [])
        aliases = list(extra)
        real = real_name_from_meta(p["metadata"].get("metaTitle"), {name})
        if real and real not in aliases:
            aliases.append(real)
        if role == "killer":
            bare = re.sub(r"^The\s+", "", name)
            if bare != name:
                aliases.append(bare)
            elif p["slug"].startswith("the-"):
                aliases.append("The " + name)
        aliases = [a for a in dict.fromkeys(aliases) if a != name]
        chap = (p.get("relatedChapter") or {}).get("slug")
        chapter_key = f"chapter:{chap}" if chap else None
        if chap and chap not in chapter_by_slug:
            print(f"! chapitre inconnu {chap} pour {p['slug']}", file=sys.stderr)
        files = media.char.get((role, p["title"]), {})
        ckey = f"{role}:{p['slug']}"
        add({
            "key": ckey, "kind": role, "name": name, "nameFr": fr_name,
            "role": role, "ownerKey": None, "chapterKey": chapter_key,
            "releaseDate": p["releaseDate"], "description": clean(p["description"]),
            "descriptionFr": clean(fp["description"]) if fp else None,
            "aliases": aliases, "inclusion": p["inclusion"], "difficulty": p.get("difficulty"),
            "media": {"icon": None,
                      "portrait": media.rel(files.get("portrait"), f"{ckey} portrait"),
                      "render": media.rel(files.get("rendu"), f"{ckey} rendu"),
                      "renderAlt": media.rel(files.get("rendu-alt")),
                      "background": media.rel(files.get("fond")),
                      "backgroundAlt": media.rel(files.get("fond-alt")),
                      "keyart": None},
            "source": {"id": p["id"], "slug": p["slug"], "slugFr": fp["slug"] if fp else None,
                       "file": f"dump/sites/official/data/page-data/game/characters/{p['slug']}.json",
                       "fileFr": f"dump/sites/official/data/page-data/fr/jeu/personnages/{fr_file}" if fr_file else None,
                       "jsonPath": "result.data.pageData"},
        })

        pp, fpp = p["powerPerks"], (fp["powerPerks"] if fp else [])
        if fp and len(pp) != len(fpp):
            print(f"! {p['slug']} : {len(pp)} powerPerks EN vs {len(fpp)} FR, noms FR ignores", file=sys.stderr)
            fpp = []
        for i, item in enumerate(pp):
            # le pouvoir d'un killer est toujours en tete ; 'eyebrow' est null sur les fiches recentes
            is_power = role == "killer" and i == 0
            if role == "killer" and i == 0 and (item.get("eyebrow") or "Power").strip() != "Power":
                print(f"! {p['slug']} : 1er item non Power ({item.get('eyebrow')})", file=sys.stderr)
            if item.get("eyebrow") and item["eyebrow"].strip() == "Power" and not is_power:
                print(f"! {p['slug']} : Power hors position 0", file=sys.stderr)
            fi = fpp[i] if fpp else {}
            iname = clean(item["title"])
            kind = "power" if is_power else "perk"
            fam = "05-pouvoirs" if is_power else "04-perks"
            row = media.perk.get((fam, role, p["title"], item["title"].strip())) or media.perk.get((fam, role, p["title"], item["title"]))
            key = f"power:{p['slug']}" if is_power else f"perk:{slug(iname)}"
            add({
                "key": key, "kind": kind, "name": iname, "nameFr": clean(fi.get("title")),
                "role": role, "ownerKey": ckey, "chapterKey": chapter_key,
                "releaseDate": p["releaseDate"], "description": clean(item.get("content")),
                "descriptionFr": clean(fi.get("content")),
                "aliases": [], "inclusion": p["inclusion"],
                "media": {"icon": media.rel(row, f"{key} icon"), "portrait": None, "render": None, "keyart": None},
                "source": {"id": f"powerPerks:{item['id']}", "slug": slug(iname), "position": i,
                           "file": f"dump/sites/official/data/page-data/game/characters/{p['slug']}.json",
                           "jsonPath": f"result.data.pageData.powerPerks[{i}]"},
            })

    # ---------------- royaumes (entrees 'maps' du Strapi) + cartes derivees ----------------
    def url_ids(node):
        return {m["url"] for m in node["medias"]}

    fr_maps = [e["node"] for e in posts_fr["maps"]["edges"]]
    for i, edge in enumerate(posts_en["maps"]["edges"]):
        n = edge["node"]
        title = clean(n["title"])
        mine = url_ids(n)
        f = max(fr_maps, key=lambda x: len(mine & url_ids(x)), default=None)
        if f is not None and not (mine & url_ids(f)):
            f = None
        rslug = slug(title)
        # Royaume non localise : le site FR donne le slug en guise de titre, ce n'est pas un nom francais.
        fr_title = clean(f["title"]) if f else None
        chaps =[c["slug"] for c in n["chapter"] if c["slug"] in chapter_by_slug] or (
            [REALM_CHAPTER_OVERRIDES[rslug]] if rslug in REALM_CHAPTER_OVERRIDES else [])
        views = sorted(r["path"].removeprefix("assets/") for r in media.map.get(rslug, []))
        cur = chapter_by_slug[chaps[0]] if chaps else None
        realm = add({
            "key": f"realm:{rslug}", "kind": "realm", "name": title if " " in title or "-" not in title else title.replace("-", " ").title(),
            "nameFr": None if fr_title == rslug else fr_title, "role": None, "ownerKey": None,
            "chapterKey": cur["key"] if cur else None,
            "releaseDate": cur["releaseDate"] if cur else None,
            "description": clean(n["description"]), "descriptionFr": clean(f["description"]) if f else None,
            "aliases": [],
            "inclusion": None,
            "media": {"icon": None, "portrait": None, "render": None, "keyart": None, "views": views},
            "source": {"id": n["id"], "slug": rslug, "file": "dump/sites/official/data/shared/postsData-en-*.json",
                       "jsonPath": f"maps.edges[{i}].node",
                       **({"extraChapterKeys": [f"chapter:{c}" for c in chaps[1:]]} if len(chaps) > 1 else {}),
                       **({"chapterSource": "override"} if not n["chapter"] and chaps else {})},
        })
        if not views:
            media.missing.append(f"{realm['key']} views")
        # cartes derivees du texte alternatif "<Royaume> Realm <Carte> Map" (confiance basse)
        subs = {}
        for m in n["medias"]:
            alt = (clean(m.get("alternativeText")) or "").rstrip("_ ")
            mm = re.search(r"\bRealm\s+(.+?)(?:\s+Map)?$", alt)
            if mm and mm.group(1).lower() not in ("exit", "misc"):
                subs.setdefault(slug(mm.group(1)), mm.group(1).strip().rstrip("_"))
        for sub in subs.values():
            add({
                "key": f"map:{rslug}--{slug(sub)}", "kind": "map", "name": sub, "nameFr": None, "role": None,
                "ownerKey": realm["key"], "chapterKey": realm["chapterKey"], "releaseDate": realm["releaseDate"],
                "description": None, "descriptionFr": None, "aliases": [], "inclusion": None,
                "confidence": "low",
                "media": {"icon": None, "portrait": None, "render": None, "keyart": None},
                "source": {"id": None, "slug": slug(sub), "derivedFrom": "medias[].alternativeText",
                           "file": "dump/sites/official/data/shared/postsData-en-*.json",
                           "jsonPath": f"maps.edges[{i}].node.medias"},
            })

    apply_overrides(elements, args.overrides)
    apply_additions(elements, args.overrides, root)
    elements.sort(key=lambda e: (["chapter", "realm", "map", "killer", "power", "survivor", "perk"].index(e["kind"]), e["key"]))
    out = {"generatedFrom": "dbd-assets dump/sites/official (deadbydaylight.com page-data Gatsby/Strapi) + index/assets.jsonl",
           "mediaRoot": "dbd-assets/assets", "format": 1,
           "counts": dict(Counter(e["kind"] for e in elements)), "elements": elements}
    args.out.parent.mkdir(parents=True, exist_ok=True)
    args.out.write_text(json.dumps(out, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")

    dup = [k for k, c in Counter(e["key"] for e in elements).items() if c > 1]
    print("elements:", len(elements), out["counts"], "| doublons de cle:", dup)
    print("media manquants:", len(media.missing), media.missing[:15])
    print("ecrit", args.out)


if __name__ == "__main__":
    main()
