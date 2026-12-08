"""Le fonds trié de dbd-assets : index, originaux et vignettes, en URL relatives à la page générée."""
from __future__ import annotations

import json
import os
from collections import defaultdict
from dataclasses import dataclass
from pathlib import Path
from urllib.parse import quote

FORMATS_RASTER = {"png", "jpg", "jpeg", "gif", "webp"}


@dataclass(frozen=True)
class Visuel:
    path: str
    famille: str
    sous_dossier: str
    nom: str
    sujet: str
    element: str
    role: str
    chapitre: str
    sortie: str
    largeur: int
    hauteur: int
    format: str
    taille: int

    @property
    def relatif(self) -> str:
        return self.path.removeprefix("assets/")

    @property
    def dossier(self) -> str:
        return self.relatif.rsplit("/", 1)[0]

    @property
    def base(self) -> str:
        return self.nom.rsplit(".", 1)[0]


class Fonds:
    def __init__(self, racine: Path, dossier_page: Path):
        self.racine = racine
        self.dossier_page = dossier_page
        lignes = (racine / "index" / "assets.jsonl").read_text(encoding="utf-8").splitlines()
        self.visuels = [self._visuel(json.loads(l)) for l in lignes if l.strip()]
        self._par_chemin = {v.relatif: v for v in self.visuels}

    @staticmethod
    def _visuel(l: dict) -> Visuel:
        return Visuel(path=l["path"], famille=l["famille"], sous_dossier=l["sous_dossier"], nom=l["nom"],
                      sujet=l["sujet"], element=l["element"], role=l["role"], chapitre=l["chapitre"],
                      sortie=l["sortie"], largeur=l["width"] or 0, hauteur=l["height"] or 0,
                      format=l["format"], taille=l["size"])

    def __getitem__(self, relatif: str) -> Visuel:
        try:
            return self._par_chemin[relatif]
        except KeyError:
            raise KeyError(f"absent du fonds trié : {relatif}") from None

    def famille(self, prefixe: str) -> list[Visuel]:
        return [v for v in self.visuels if v.relatif.startswith(prefixe)]

    def par_dossier(self, prefixe: str) -> dict[str, list[Visuel]]:
        groupes: dict[str, list[Visuel]] = defaultdict(list)
        for v in self.famille(prefixe):
            groupes[v.dossier].append(v)
        return dict(groupes)

    def _url(self, chemin: Path) -> str:
        return quote(Path(os.path.relpath(chemin, self.dossier_page)).as_posix())

    def original(self, cle: str | Visuel) -> str:
        v = self[cle] if isinstance(cle, str) else cle
        return self._url(self.racine / v.path)

    def vignette(self, cle: str | Visuel) -> str:
        v = self[cle] if isinstance(cle, str) else cle
        if v.format in FORMATS_RASTER:
            chemin = (self.racine / "vignettes" / v.relatif).with_suffix(".webp")
            if chemin.exists():
                return self._url(chemin)
        return self.original(v)

    def chemin_absolu(self, relatif: str) -> Path:
        return self.racine / "assets" / relatif
