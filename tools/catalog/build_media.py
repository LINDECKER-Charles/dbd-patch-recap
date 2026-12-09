#!/usr/bin/env python3
"""
build_media.py - visuels servis par l'image web, derives du fonds de dbd-assets (ADR 0016).

Usage : python -I -X utf8 build_media.py <chemin dbd-assets> [--out media]

Seuls les chemins que l'API peut emettre sont derives : champs icon, portrait, render, background, views
et keyart des blocs `media` du referentiel (catalog.seed.json, overrides.json) et chemins de l'index des
icones du jeu (icons.seed.json). <dbd-assets>/assets/<chemin> donne <out>/<chemin>.webp : nginx sert la
copie derivee (try_files $uri.webp), si bien que le referentiel garde les chemins du fonds.

Chaque copie prend la plus grande taille qu'exige l'un des usages de son chemin, sans jamais agrandir.
Elle perd toute metadonnee (EXIF, XMP, profil ICC converti en sRGB) ; un GIF anime reste anime. Un fichier inchange n'est pas
reecrit ; une copie que plus aucun chemin ne reclame est supprimee.
"""
from __future__ import annotations

import argparse
import io
import json
import sys
from dataclasses import dataclass
from pathlib import Path
from typing import TYPE_CHECKING

if TYPE_CHECKING:
    from PIL import Image

HERE = Path(__file__).resolve().parent
SOURCES = ("catalog.seed.json", "overrides.json")
ICON_INDEX = "icons.seed.json"
SUFFIX = ".webp"


@dataclass(frozen=True)
class Usage:
    """Taille d'affichage d'un usage, triplee pour les ecrans denses (mobile d'abord)."""

    width: int | None = None
    height: int | None = None
    short_side: int | None = None
    lossless: bool = False

    def scale(self, width: int, height: int) -> float:
        limits = []
        if self.width:
            limits.append(self.width / width)
        if self.height:
            limits.append(self.height / height)
        if self.short_side:
            limits.append(self.short_side / min(width, height))
        return min([1.0, *limits])


# IconeElement : 64 px CSS au plus. Glyphes a fond transparent : sans perte, pour garder leurs bords nets.
ICON = Usage(width=192, height=192, lossless=True)
# Portrait et vue de map servent d'icone, en `cover` dans un carre de 64 px CSS.
COVER_ICON = Usage(short_side=192)
# Fiche element : rendu haut de 300 px CSS, fond en `cover` sur toute la largeur.
RENDER = Usage(width=1800, height=900)
BACKGROUND = Usage(width=1920, height=1920)
# Chronologie et fiche patch : key art declare 1600 x 900.
KEYART = Usage(width=1600, height=1600)
FIELDS = {
    "icon": ICON,
    "portrait": COVER_ICON,
    "views": COVER_ICON,
    "render": RENDER,
    "background": BACKGROUND,
    "keyart": KEYART,
}


def served_usages(catalog_dir: Path = HERE) -> dict[str, list[Usage]]:
    """Chemin relatif au fonds -> usages qui l'exigent, pour tout chemin que l'API peut emettre."""
    usages: dict[str, list[Usage]] = {}

    def add(path: object, usage: Usage) -> None:
        if isinstance(path, str) and path.strip():
            usages.setdefault(path.replace("\\", "/").strip("/"), []).append(usage)

    def walk(node: object) -> None:
        if isinstance(node, dict):
            for key, value in node.items():
                if key == "media" and isinstance(value, dict):
                    for field, usage in FIELDS.items():
                        entry = value.get(field)
                        for path in entry if isinstance(entry, list) else [entry]:
                            add(path, usage)
                else:
                    walk(value)
        elif isinstance(node, list):
            for item in node:
                walk(item)

    for name in SOURCES:
        walk(json.loads((catalog_dir / name).read_text(encoding="utf-8")))
    for icon in json.loads((catalog_dir / ICON_INDEX).read_text(encoding="utf-8"))["icons"]:
        add(icon["path"], ICON)
    return usages


def derived_name(path: str) -> str:
    return path + SUFFIX


def encode(source: Path, usages: list[Usage]) -> bytes:
    """Copie WebP d'un visuel. Un GIF anime le reste : le site officiel anime certaines icones de pouvoir."""
    from PIL import Image, ImageSequence  # Import tardif : les tests de coherence tournent sans Pillow.

    with Image.open(source) as opened:
        frames = [to_srgb(frame) for frame in ImageSequence.Iterator(opened)]
        durations = [frame.info.get("duration", 100) for frame in ImageSequence.Iterator(opened)]
        loop = opened.info.get("loop", 0)
    scale = max(usage.scale(*frames[0].size) for usage in usages)
    if scale < 1.0:
        size = (max(1, round(frames[0].width * scale)), max(1, round(frames[0].height * scale)))
        frames = [frame.resize(size, Image.Resampling.LANCZOS) for frame in frames]
    # Effort 4 : l'effort maximal (6, qualite 100 sans perte) coute 50 fois le temps pour 2 % de gain.
    # Une animation sans perte peserait 4 Mo pour une icone de 64 px : elle passe avec perte.
    if len(frames) == 1 and all(usage.lossless for usage in usages):
        options = {"lossless": True, "quality": 80, "method": 4, "exact": False}
    else:
        options = {"quality": 85, "alpha_quality": 100, "method": 4}
    if len(frames) > 1:
        options |= {"save_all": True, "append_images": frames[1:], "duration": durations, "loop": loop}
    buffer = io.BytesIO()
    frames[0].save(buffer, "WEBP", **options)
    return buffer.getvalue()


def to_srgb(frame: Image.Image) -> Image.Image:
    """Image RGB(A) en sRGB, sans aucune metadonnee (EXIF, XMP, profil)."""
    from PIL import ImageCms

    profile = frame.info.get("icc_profile")
    alpha = frame.mode in ("RGBA", "LA", "PA") or (frame.mode == "P" and "transparency" in frame.info)
    image = frame.convert("RGBA" if alpha else "RGB")
    if profile:
        image = ImageCms.profileToProfile(
            image,
            ImageCms.ImageCmsProfile(io.BytesIO(profile)),
            ImageCms.createProfile("sRGB"),
            outputMode=image.mode,
        )
    image.info.clear()
    return image


def build(assets: Path, out: Path, catalog_dir: Path = HERE) -> tuple[int, int, int]:
    usages = served_usages(catalog_dir)
    missing = sorted(path for path in usages if not (assets / path).is_file())
    if missing:
        raise SystemExit(f"{len(missing)} chemin(s) absent(s) du fonds, dont : {', '.join(missing[:5])}")

    written = 0
    for path in sorted(usages):
        target = out / derived_name(path)
        data = encode(assets / path, usages[path])
        if not target.is_file() or target.read_bytes() != data:
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(data)
            written += 1

    expected = {out / derived_name(path) for path in usages}
    removed = 0
    for orphan in sorted(p for p in out.rglob(f"*{SUFFIX}") if p not in expected):
        orphan.unlink()
        removed += 1
    for folder in sorted((p for p in out.rglob("*") if p.is_dir()), reverse=True):
        if not any(folder.iterdir()):
            folder.rmdir()
    return len(usages), written, removed


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("dbd_assets", type=Path, help="racine du depot dbd-assets")
    parser.add_argument("--out", type=Path, default=HERE.parent.parent / "media")
    args = parser.parse_args()
    assets = args.dbd_assets.resolve() / "assets"
    if not assets.is_dir():
        print(f"fonds introuvable : {assets}", file=sys.stderr)
        return 1
    total, written, removed = build(assets, args.out.resolve())
    size = sum(p.stat().st_size for p in args.out.rglob(f"*{SUFFIX}"))
    print(f"{total} visuels, {written} ecrits, {removed} supprimes, {size / 1e6:.1f} Mo")
    return 0


if __name__ == "__main__":
    sys.exit(main())
