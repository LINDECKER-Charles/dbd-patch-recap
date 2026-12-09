#!/usr/bin/env python3
"""
build_icon_index.py - index des icones du jeu (perks, add-ons, objets, offrandes) pour la regle Icone de l'API.

Source : <dbd-assets>/index/complements.jsonl, lignes "jeu" ecrites par scripts/dbd_complements.py de dbd-assets
(icones extraites des fichiers du jeu, depot IIInitiationnn/BloodEmporium a un commit fige, ADR 0013).

Usage : python -I -X utf8 build_icon_index.py <chemin dbd-assets> [--seed catalog.seed.json] [--out icons.seed.json]

Chaque icone devient une entree { kind, name, role, ownerKey, path } :
  kind      perk | addon | item | offering (une "mystery box" est un objet) ;
  name      nom du jeu ; un nom double « Ancien / Nouveau » d'une perk renommee donne une entree par nom, chacune vers
            le fichier qui lui correspond (l'icone alternative porte le nouveau nom) ;
  role      killer | survivor | null (categories "universal" et "retired" du jeu) ;
  ownerKey  killer:<slug> du referentiel pour un add-on de tueur (categorie du jeu appariee par alias ou nom reel,
            une categorie inconnue est une erreur), sinon null ;
  path      relatif a <dbd-assets>/assets ; un fichier absent du fonds est une erreur.
L'appariement a un element (nom, type, proprietaire) est fait par l'API (ElementIconRule), pas ici.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
import unicodedata
from collections import Counter
from pathlib import Path

HERE = Path(__file__).resolve().parent
KINDS = {"perk": "perk", "add-on": "addon", "item": "item", "mystery_box": "item", "offering": "offering"}
ROLES = {"killer": "killer", "survivor": "survivor", "universal": None, "retired": None}
# Contenu jamais sorti : aucune note ne le cite.
SKIPPED_CATEGORIES = {"unused"}
# Prefixe des identifiants de fichier du jeu, retire pour comparer un identifiant a un nom.
FILE_PREFIX = re.compile(r"^(?:T_UI_)?icons?(?:Perks|Addon|Favors|Items|Help)_", re.I)


def compact(text: str) -> str:
    text = unicodedata.normalize("NFKD", text).encode("ascii", "ignore").decode()
    return re.sub(r"[^a-z0-9]", "", text.lower())


def words(text: str) -> str:
    """Forme de comparaison des noms de tueur : sans accents ni ponctuation, sans « The » initial."""
    text = unicodedata.normalize("NFKD", text).encode("ascii", "ignore").decode().lower()
    return re.sub(r"^the ", "", " ".join(re.findall(r"[a-z0-9]+", text)))


def killer_keys(seed: dict) -> dict[str, str]:
    index: dict[str, set[str]] = {}
    for element in seed["elements"]:
        if element["kind"] == "killer":
            for name in [element["name"], *element.get("aliases", [])]:
                index.setdefault(words(name), set()).add(element["key"])
    return {name: next(iter(keys)) for name, keys in index.items() if len(keys) == 1}


def owner_of(category: str, categories: dict[str, dict], killers: dict[str, str]) -> str | None:
    if category in ROLES:
        return None
    row = categories.get(category)
    if row is None:
        sys.exit(f"categorie du jeu {category!r} : ni role ni tueur connu de complements.jsonl")
    for name in (row["alias"], row["nom"]):
        if key := killers.get(words(name)):
            return key
    sys.exit(f"categorie du jeu {category!r} ({row['alias']} / {row['nom']}) : aucun tueur du referentiel")


def names_and_paths(row: dict) -> list[tuple[str, str]]:
    """(nom, chemin) d'une icone ; l'icone alternative va au nom qu'elle porte."""
    parts = [part.strip() for part in row["nom"].split(" / ") if part.strip()]
    alternate = compact(FILE_PREFIX.sub("", row["alternatif"])) if row.get("alternatif") else None
    return [(part, row["pathAlternatif"] if alternate and compact(part) == alternate else row["path"]) for part in parts]


def main() -> None:
    sys.stdout.reconfigure(encoding="utf-8")
    ap = argparse.ArgumentParser(description=__doc__.strip().splitlines()[0])
    ap.add_argument("assets_repo", type=Path)
    ap.add_argument("--seed", type=Path, default=HERE / "catalog.seed.json")
    ap.add_argument("--out", type=Path, default=HERE / "icons.seed.json")
    args = ap.parse_args()

    root = args.assets_repo.resolve()
    rows = [json.loads(line) for line in (root / "index" / "complements.jsonl").read_text(encoding="utf-8").splitlines()
            if line.strip()]
    game = [row for row in rows if row["source"] == "jeu"]
    if not game:
        sys.exit("complements.jsonl sans ligne 'jeu' : lancer scripts/dbd_complements.py --sources jeu")
    commits = {row["commit"] for row in game}
    if len(commits) != 1:
        sys.exit(f"complements.jsonl melange plusieurs commits du depot : {sorted(commits)}")

    categories = {row["categorie"]: row for row in game if row["famille"] == "categorie"}
    killers = killer_keys(json.loads(args.seed.read_text(encoding="utf-8")))
    icons, seen = [], set()
    for row in (row for row in game if row["famille"] == "icone" and row["categorie"] not in SKIPPED_CATEGORIES):
        kind = KINDS[row["type"]]
        owner = owner_of(row["categorie"], categories, killers) if kind == "addon" else None
        role = "killer" if owner else ROLES.get(row["categorie"], "killer")
        for name, path in names_and_paths(row):
            rel = path.removeprefix("assets/")
            if not (root / "assets" / rel).is_file():
                sys.exit(f"{row['id']} : {rel} absent du fonds")
            entry = {"kind": kind, "name": name, "role": role, "ownerKey": owner, "path": rel}
            if (identity := tuple(entry.values())) not in seen:
                seen.add(identity)
                icons.append(entry)

    icons.sort(key=lambda e: (e["kind"], e["ownerKey"] or "", e["name"].lower(), e["path"]))
    out = {"format": 1,
           "generatedFrom": f"dbd-assets index/complements.jsonl, source jeu {game[0]['depot']}@{commits.pop()}",
           "mediaRoot": "dbd-assets/assets",
           "counts": dict(sorted(Counter(e["kind"] for e in icons).items())),
           "icons": icons}
    args.out.write_text(json.dumps(out, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
    owners = Counter(e["ownerKey"] for e in icons if e["kind"] == "addon")
    print("icones:", len(icons), out["counts"], "| add-ons de tueur:", sum(n for k, n in owners.items() if k),
          "sur", len([k for k in owners if k]), "tueurs")
    print("ecrit", args.out)


if __name__ == "__main__":
    main()
