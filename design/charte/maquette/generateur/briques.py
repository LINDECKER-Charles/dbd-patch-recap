"""Briques HTML de la charte (classes pr-* de components/bundle.css), partagées par les écrans et la planche."""
from __future__ import annotations

from html import escape as h

MOIS = ("janv.", "févr.", "mars", "avr.", "mai", "juin", "juil.", "août", "sept.", "oct.", "nov.", "déc.")
MOIS_LONGS = ("janvier", "février", "mars", "avril", "mai", "juin", "juillet", "août", "septembre", "octobre",
              "novembre", "décembre")

NATURES = {
    "ajout": ("Ajout", '<path fill="currentColor" d="M5 0h2v5h5v2H7v5H5V7H0V5h5z"/>'),
    "buff": ("Buff", '<path fill="currentColor" d="M6 1l6 10H0z"/>'),
    "nerf": ("Nerf", '<path fill="currentColor" d="M0 1h12L6 11z"/>'),
    "refonte": ("Refonte", '<g fill="none" stroke="currentColor" stroke-width="1.6"><path d="M10.2 4.6A4.4 4.4 0 0 0 2.4 3.2"/>'
                           '<path d="M1.8 7.4a4.4 4.4 0 0 0 7.8 1.4"/><path d="M2.2 .8v2.6h2.6"/><path d="M9.8 11.2V8.6H7.2"/></g>'),
    "retrait": ("Retrait", '<path fill="none" stroke="currentColor" stroke-width="2" d="M2 2l8 8M10 2l-8 8"/>'),
    "correctif": ("Correctif", '<path fill="none" stroke="currentColor" stroke-width="2" d="M1.5 6.5l3 3 6-7"/>'),
    "confort": ("Confort", '<path fill="currentColor" d="M6 0l1.5 4.5L12 6l-4.5 1.5L6 12l-1.5-4.5L0 6l4.5-1.5z"/>'),
    "non-classee": ("Non classée", '<g fill="none" stroke="currentColor" stroke-width="1.6"><path d="M3.8 4a2.2 2.2 0 1 1 3.2 2c-.7.4-1 .8-1 1.6v.4"/>'
                                   '<circle cx="6" cy="10.6" r=".9" fill="currentColor" stroke="none"/></g>'),
}
PATCHS = {"chapitre": "Chapitre", "mi-chapitre": "Mi-chapitre", "ptb": "PTB", "hotfix": "Hotfix",
          "bugfix": "Bugfix", "backend": "Backend"}

ICONES = {
    "lien": '<path d="M5 1.5H1.5v9h9V7M7 1.5h3.5V5M10.5 1.5L5.5 6.5"/>',
    "loupe": '<circle cx="5" cy="5" r="3.6"/><path d="M7.8 7.8l3.2 3.2"/>',
    "retour": '<path d="M7.5 1.5L3 6l4.5 4.5"/>',
    "chevron": '<path d="M4.5 1.5L9 6l-4.5 4.5"/>',
    "bas": '<path d="M1.5 4.5L6 9l4.5-4.5"/>',
    "recap": '<path d="M1.5 2h9M1.5 6h9M1.5 10h5.5"/>',
    "chrono": '<circle cx="6" cy="6" r="4.6"/><path d="M6 3.2V6l2 1.4"/>',
    "calendrier": '<rect x="1.5" y="2.5" width="9" height="8"/><path d="M1.5 5h9M4 1v3M8 1v3"/>',
    "hors-ligne": '<path d="M1 4.2a7 7 0 0 1 10 0M2.8 6.2a4.4 4.4 0 0 1 6.4 0M4.7 8.2a1.8 1.8 0 0 1 2.6 0M1.5 1.5l9 9"/>',
}


def icone(nom: str, classe: str = "mq-ico") -> str:
    return (f'<svg class="{classe}" viewBox="0 0 12 12" aria-hidden="true" fill="none" stroke="currentColor" '
            f'stroke-width="1.5" stroke-linecap="square">{ICONES[nom]}</svg>')


def date_courte(iso: str) -> str:
    annee, mois, jour = iso.split("-")
    return f"{int(jour)} {MOIS[int(mois) - 1]} {annee}"


def mois_long(iso: str) -> str:
    annee, mois, _ = iso.split("-")
    return f"{MOIS_LONGS[int(mois) - 1]} {annee}"


def nature(cle: str) -> str:
    libelle, trace = NATURES[cle]
    return (f'<span class="pr-nature pr-nature--{cle}"><svg viewBox="0 0 12 12" aria-hidden="true">{trace}</svg>'
            f'{libelle}</span>')


def patch(cle: str) -> str:
    return f'<span class="pr-patch pr-patch--{cle}">{PATCHS[cle]}</span>'


def source(texte: str) -> str:
    return f'<a class="pr-source" href="#">{h(texte)}{icone("lien", "")}</a>'


def image(url: str, alt: str = "", classe: str = "", largeur: int = 0, hauteur: int = 0, paresseuse: bool = True) -> str:
    attributs = [f'src="{url}"', f'alt="{h(alt)}"']
    if classe:
        attributs.append(f'class="{classe}"')
    if largeur and hauteur:
        attributs.append(f'width="{largeur}" height="{hauteur}"')
    if paresseuse:
        attributs.append('loading="lazy" decoding="async"')
    return f"<img {' '.join(attributs)}>"


def en_tete_categorie(titre: str, compte: int) -> str:
    return (f'<header class="pr-section"><h2 class="pr-section__titre">{h(titre)}</h2>'
            f'<span class="pr-section__compte">{compte}</span></header>')


def carte_changement(icone_url: str, type_: str, nom: str, natures: list[str], type_patch: str, texte: str,
                     reference: str, etapes: str = "", portrait: bool = False) -> str:
    classe_icone = "pr-change__icone mq-portrait" if portrait else "pr-change__icone"
    pied = f'<a class="pr-change__etapes" href="#">{h(etapes)}</a>' if etapes else "<span></span>"
    return f'''<article class="pr-change">
  {image(icone_url, classe=classe_icone, paresseuse=False)}
  <div class="pr-change__corps">
    <p class="pr-change__type">{h(type_)}</p>
    <h3 class="pr-change__nom" lang="en">{h(nom)}</h3>
    <div class="pr-change__badges">{"".join(nature(n) for n in natures)}{patch(type_patch)}</div>
    <p class="pr-change__texte" lang="en">{h(texte)}</p>
    <div class="pr-change__pied">{pied}{source(reference)}</div>
  </div>
</article>'''


def selecteur_role(actif: str, pictos: dict[str, str]) -> str:
    options = [("tueur", "Tueurs"), ("survivant", "Survivants"), ("tous", "Les deux")]
    segments = []
    for cle, libelle in options:
        picto = f'<img src="{pictos[cle]}" alt="">' if cle in pictos else ""
        segments.append(f'<button class="pr-role__opt pr-role__opt--{cle}" role="radio" type="button" '
                        f'aria-checked="{"true" if cle == actif else "false"}">{picto}{libelle}</button>')
    return f'<div class="pr-role" role="radiogroup" aria-label="Rôle">{"".join(segments)}</div>'


def barre_filtres(libelle: str, options: list[str], actives: set[str], compte: str, effacer: bool = True) -> str:
    puces = "".join(f'<button class="pr-puce" type="button" aria-pressed="{"true" if o in actives else "false"}">'
                    f'{h(o)}</button>' for o in options)
    effacer = ('<button class="pr-btn pr-btn--discret mq-effacer" type="button">Tout effacer</button>'
               if actives and effacer else "")
    return (f'<div class="mq-filtres"><p class="pr-legende">{h(libelle)}</p>'
            f'<div class="pr-filtres" role="group" aria-label="{h(libelle)}">{puces}</div>'
            f'<div class="mq-filtres__pied"><p class="pr-compte" aria-live="polite">{compte}</p>{effacer}</div></div>')
