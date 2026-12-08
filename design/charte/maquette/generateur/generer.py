"""Génère la maquette locale de DBD Patch Recap : écrans mobiles, états, charte et catalogue du fonds trié.

Les valeurs viennent de design/charte/project (tokens.json, components/bundle.css, fonts/) ; les images sont
lues en place dans le dépôt dbd-assets (originaux et vignettes), par chemins relatifs : rien n'est copié.

    python -I design/charte/maquette/generateur/generer.py [--fonds F:/Git/dbd-assets] [--sortie <index.html>]
"""
from __future__ import annotations

import argparse
import base64
import json
import re
import sys
from datetime import date
from pathlib import Path

ICI = Path(__file__).resolve().parent
sys.path.insert(0, str(ICI))

from briques import date_courte  # noqa: E402
from catalogue import Catalogue  # noqa: E402
from ecrans import Ecrans  # noqa: E402
from fonds import Fonds  # noqa: E402
from planche_charte import PlancheCharte  # noqa: E402

CHARTE = ICI.parent.parent / "project"
POLICE_REFERENCE = "01-polices/impact-label/ImpactLabel.woff2"


def _data_uri(chemin: Path, mime: str) -> str:
    return f"data:{mime};base64,{base64.b64encode(chemin.read_bytes()).decode('ascii')}"


def css_polices(jetons: dict, fonds: Fonds) -> str:
    faces = [f"@font-face{{font-family:'{p['family']}';src:url({_data_uri(CHARTE / p['file'], 'font/woff2')}) format('woff2');"
             f"font-weight:{p['weight']};font-style:{p.get('style', 'normal')};font-display:block}}"
             for p in jetons["type"]["fonts"]]
    faces.append(f"@font-face{{font-family:'Impact Label';src:url({_data_uri(fonds.chemin_absolu(POLICE_REFERENCE), 'font/woff2')}) "
                 "format('woff2');font-display:block}")
    return "\n".join(faces)


def css_jetons(jetons: dict) -> str:
    alias = lambda valeur: re.sub(r"^\{(.+)\}$", r"var(--\1)", valeur)
    declarations = [f"--{t['name']}:{alias(t['value'])}" for t in jetons["color"]["tokens"]]
    for famille in ("spacing", "radius", "shadow", "forme"):
        declarations += [f"--{t['name']}:{t['value']}" for t in jetons.get(famille, {}).get("tokens", [])]
    declarations += [f"--font-{cle}:{pile}" for cle, pile in jetons["type"]["families"].items()]
    return ":root{" + ";".join(declarations) + "}"


def nombre_glyphes(jetons: dict) -> dict[str, int]:
    try:
        from fontTools.ttLib import TTFont
    except ImportError:
        return {}
    return {f"{p['family']} {p['weight']}": len(TTFont(CHARTE / p["file"]).getBestCmap()) for p in jetons["type"]["fonts"]}


def _espaces(n: int) -> str:
    return f"{n:,}".replace(",", "\u202f")


def page(jetons: dict, fonds: Fonds) -> str:
    ecrans, charte, catalogue = Ecrans(fonds), PlancheCharte(jetons, fonds), Catalogue(fonds)
    persos = len(fonds.par_dossier("03-personnages/"))
    chiffres = [(_espaces(len(fonds.visuels)), "visuels triés"), (persos, "personnages"),
                (len(fonds.famille("04-perks/")), "compétences"), (len(fonds.famille("05-pouvoirs/")), "pouvoirs"),
                (len(fonds.par_dossier("06-maps/")), "maps"), (len(fonds.par_dossier("07-chapitres/")), "chapitres"),
                (len(fonds.par_dossier("08-mises-a-jour/")), "articles")]
    chiffres_html = "".join(f"<div><dt>{libelle}</dt><dd>{n}</dd></div>" for n, libelle in chiffres)
    styles = "\n".join((css_polices(jetons, fonds), css_jetons(jetons),
                        (CHARTE / "components" / "bundle.css").read_text(encoding="utf-8"),
                        (ICI / "maquette.css").read_text(encoding="utf-8")))
    script = (ICI / "maquette.js").read_text(encoding="utf-8")
    fond_ouverture = fonds.original(ecrans.chapitre)
    return f'''<!doctype html>
<html lang="fr" data-theme="nuit">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>DBD Patch Recap — maquette et charte</title>
<style>
{styles}
</style>
</head>
<body>
<header class="mq-nav">
  <a class="mq-nav__marque" href="#haut">DBD Patch Recap</a>
  <a href="#ecrans">Écrans</a><a href="#etats">États</a><a href="#charte">Charte</a><a href="#assets">Assets</a>
  <span class="mq-nav__meta">Maquette locale · générée le {date_courte(date.today().isoformat())}</span>
</header>
<section class="mq-hero" id="haut" style="--mq-hero:url('{fond_ouverture}')">
  <div class="mq-hero__texte">
    <p class="pr-legende">Maquette et charte graphique</p>
    <h1 class="mq-hero__titre">DBD Patch Recap</h1>
    <p class="mq-hero__slogan">Ce qui a changé dans Dead by Daylight depuis votre dernière partie.</p>
    <dl class="mq-chiffres">{chiffres_html}</dl>
    <p class="mq-hero__note">Application non officielle, sans lien avec Behaviour Interactive. Visuels © Behaviour Interactive Inc. : leur emploi dans l'application dépend de la question Q10.</p>
  </div>
</section>
<main>
  <section class="mq-section" id="ecrans">
    <header class="mq-section__tete"><h2 class="mq-h1">Écrans</h2>
      <p class="mq-intro">Mobile de référence, 390 × 844. Chaque écran défile dans son cadre. Les composants sont ceux de la charte (<code>components/bundle.css</code>), les visuels ceux du fonds trié.</p></header>
    <div class="mq-ecrans">{ecrans.recap()}{ecrans.chronologie()}{ecrans.fiche()}{ecrans.recherche()}</div>
  </section>
  <section class="mq-section" id="etats">
    <header class="mq-section__tete"><h2 class="mq-h1">États</h2>
      <p class="mq-intro">Ce que montre le récap quand les données manquent, tardent ou ne correspondent à rien. Le contenu précédent reste tant que c'est possible.</p></header>
    <div class="mq-ecrans">{ecrans.etats()}</div>
  </section>
  <section class="mq-section" id="charte">
    <header class="mq-section__tete"><h2 class="mq-h1">Charte</h2>
      <p class="mq-intro">Un seul thème, Nuit. Valeurs lues dans <code>design/charte/project/tokens.json</code> ; contrastes calculés à la génération (WCAG 2).</p></header>
    <div class="mq-sous-section"><h3 class="mq-h2">Couleurs</h3>{charte.couleurs_html()}</div>
    <div class="mq-sous-section"><h3 class="mq-h2">Typographie</h3>{charte.typographie_html()}</div>
    <div class="mq-sous-section"><h3 class="mq-h2">Polices</h3>{charte.polices_html(nombre_glyphes(jetons))}</div>
    <div class="mq-sous-section"><h3 class="mq-h2">Formes et mesures</h3>{charte.formes_html()}</div>
    <div class="mq-sous-section"><h3 class="mq-h2">Composants</h3>{charte.composants_html()}</div>
  </section>
  <section class="mq-section" id="assets">
    <header class="mq-section__tete"><h2 class="mq-h1">Assets</h2>
      <p class="mq-intro">Le fonds trié de <code>dbd-assets</code>, famille par famille. Chaque vignette ouvre l'original ; le survol donne son chemin. Les mesures sont celles des originaux.</p></header>
    {catalogue.html()}
  </section>
</main>
<script>
{script}
</script>
</body>
</html>
'''


def main() -> int:
    sys.stdout.reconfigure(encoding="utf-8")
    parseur = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parseur.add_argument("--fonds", type=Path, default=ICI.parents[4] / "dbd-assets",
                         help="racine du dépôt dbd-assets (assets/, vignettes/, index/)")
    parseur.add_argument("--sortie", type=Path, default=ICI.parent / "index.html")
    args = parseur.parse_args()

    if not (args.fonds / "index" / "assets.jsonl").exists():
        parseur.error(f"index du fonds introuvable sous {args.fonds}")
    if not (args.fonds / "vignettes").exists():
        print("vignettes absentes : lancer d'abord scripts/dbd_vignettes.py dans dbd-assets (les originaux serviront)")
    jetons = json.loads((CHARTE / "tokens.json").read_text(encoding="utf-8"))
    fonds = Fonds(args.fonds.resolve(), args.sortie.resolve().parent)
    html = page(jetons, fonds)
    args.sortie.write_text(html, encoding="utf-8", newline="\n")
    print(f"{args.sortie} · {len(html) / 1e3:.0f} ko · {len(fonds.visuels)} visuels référencés")
    return 0


if __name__ == "__main__":
    sys.exit(main())
