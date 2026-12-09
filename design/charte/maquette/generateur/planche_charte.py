"""Planche visuelle de la charte : couleurs avec contrastes, typographie, polices, formes et composants."""
from __future__ import annotations

import re
from html import escape as h

from briques import NATURES, PATCHS, barre_filtres, icone, image, nature, patch, selecteur_role, source
from fonds import Fonds

GROUPES_COULEURS = (
    ("Fonds", "Du plus profond au plus haut. Les cartes se détachent par la surface, jamais par une ombre.",
     ("fond", "fond-barre", "surface", "surface-haute")),
    ("Texte et bordures", "Blanc pour lire, gris doux pour situer, gris discret pour le tertiaire.",
     ("texte", "texte-doux", "texte-discret", "bordure", "bordure-claire")),
    ("Marque", "Un seul rouge, en aplat ou en contour ; l'or reste rare.",
     ("rouge", "rouge-survol", "rouge-sombre", "rouge-nuit", "or", "or-sombre")),
    ("Rôles", "Toujours avec le libellé ou le pictogramme du rôle.", ("role-tueur", "role-survivant")),
    ("Natures de changement", "Ajout de la charte : couleur, glyphe et mot, lisibles sans la couleur.",
     ("nature-ajout", "nature-buff", "nature-nerf", "nature-refonte", "nature-neutre")),
)
STYLES_CAPITALES = {"titre-ecran", "titre-page", "titre-section", "bouton", "etiquette", "meta"}
SPECIMENS = (
    ("Roboto Condensed", 700, "Titres, boutons, étiquettes", "DEPUIS VOTRE DERNIÈRE PARTIE"),
    ("Roboto Condensed", 400, "Versions, segments", "Chapitre 47 · Mi-chapitre · 10.4.0"),
    ("Roboto", 400, "Corps et citations", "Increased the Exhausted duration to 60 seconds (was 40 seconds)."),
    ("Roboto", 700, "Méta et emphase", "COMPÉTENCE · MEG THOMAS"),
)


def _rgb(hexa: str) -> tuple[float, ...]:
    hexa = hexa.lstrip("#")
    if len(hexa) == 3:
        hexa = "".join(c * 2 for c in hexa)
    return tuple(int(hexa[i:i + 2], 16) / 255 for i in (0, 2, 4))


def _luminance(hexa: str) -> float:
    lin = [c / 12.92 if c <= 0.03928 else ((c + 0.055) / 1.055) ** 2.4 for c in _rgb(hexa)]
    return 0.2126 * lin[0] + 0.7152 * lin[1] + 0.0722 * lin[2]


def contraste(a: str, b: str) -> float:
    la, lb = sorted((_luminance(a), _luminance(b)), reverse=True)
    return (la + 0.05) / (lb + 0.05)


def _virgule(x: float) -> str:
    return f"{x:.1f}".replace(".", ",")


class PlancheCharte:
    def __init__(self, jetons: dict, fonds: Fonds):
        self.jetons = jetons
        self.fonds = fonds
        self.couleurs = {t["name"]: t for t in jetons["color"]["tokens"]}

    def resoudre(self, nom: str) -> str:
        valeur = self.couleurs[nom]["value"]
        alias = re.fullmatch(r"\{(.+)\}", valeur)
        return self.resoudre(alias.group(1)) if alias else valeur

    # --- Couleurs --------------------------------------------------------------------------------

    def _case(self, nom: str) -> str:
        jeton = self.couleurs[nom]
        valeur = self.resoudre(nom)
        alias = re.fullmatch(r"\{(.+)\}", jeton["value"])
        source_site = re.search(r"Source : ([^.]+)\.", jeton["usage"])
        if alias:
            origine = f"= {alias.group(1)}"
        elif "Ajout charte" in jeton["usage"]:
            origine = "ajout charte"
        else:
            origine = "site : " + source_site.group(1).replace("`", "") if source_site else ""
        sur_blanc, sur_noir = contraste("#ffffff", valeur), contraste(valeur, "#000000")
        encre = "#ffffff" if sur_blanc >= sur_noir else "#000000"
        meilleur = max(sur_blanc, sur_noir)
        emploi = jeton["usage"].split(". ")[0].rstrip(".")
        return f'''<figure class="mq-case">
  <div class="mq-case__couleur" style="background:{valeur};color:{encre}"><span class="mq-case__aa">Aa</span><span>{_virgule(meilleur)}:1</span></div>
  <figcaption><code>{nom}</code><span class="mq-case__hex">{valeur}</span><span class="mq-case__origine">{h(origine)}</span>
    <span class="mq-case__ratios">blanc dessus {_virgule(sur_blanc)} · sur noir {_virgule(sur_noir)}</span>
    <span class="mq-case__emploi">{h(emploi)}.</span></figcaption>
</figure>'''

    def couleurs_html(self) -> str:
        blocs = "".join(f'''<div class="mq-groupe-couleurs"><h3 class="mq-h3">{titre}</h3><p class="mq-intro">{intro}</p>
  <div class="mq-nuancier">{"".join(self._case(n) for n in noms)}</div></div>''' for titre, intro, noms in GROUPES_COULEURS)
        natures = "".join(f"<li>{nature(cle)}</li>" for cle in NATURES)
        return f'''{blocs}
<div class="mq-encart"><h3 class="mq-h3">Natures en situation, sur <code>surface</code></h3>
  <ul class="mq-rangee-badges">{natures}</ul>
  <p class="mq-intro">Buff et Nerf s'opposent par la forme (▲ ▼) et sur l'axe bleu–orange : distincts pour les trois daltonismes courants. Jamais de vert, jamais le rouge de marque pour Nerf.</p></div>'''

    # --- Typographie -----------------------------------------------------------------------------

    def typographie_html(self) -> str:
        familles = self.jetons["type"]["families"]
        lignes = []
        for groupe in self.jetons["type"]["groups"]:
            for style in groupe["styles"]:
                famille = style.get("family", groupe["family"])
                css = (f"font-family:var(--font-{famille});font-size:{style['fontSize']};line-height:{style['lineHeight']};"
                       f"font-weight:{style['fontWeight']};letter-spacing:{style.get('letterSpacing', '0')};"
                       + ("text-transform:uppercase;" if style["name"] in STYLES_CAPITALES else "")
                       + ("font-variant-numeric:tabular-nums;" if style["name"] == "version" else ""))
                lignes.append(f'''<div class="mq-type">
  <div class="mq-type__meta"><code>{style["name"]}</code><span>{style["fontSize"]} / {style["lineHeight"]} · {style["fontWeight"]}</span>
    <span>{h(familles[famille].split(",")[0].strip(chr(34)))}</span></div>
  <p class="mq-type__exemple" style="{css}">{h(style.get("sample", ""))}</p>
  <p class="mq-type__emploi">{h(style.get("usage", "").split(". ")[0].rstrip("."))}.</p>
</div>''')
        return f'<div class="mq-types">{"".join(lignes)}</div>'

    def polices_html(self, glyphes: dict[str, int]) -> str:
        cartes = []
        for famille, graisse, emploi, exemple in SPECIMENS:
            cle = f"{famille} {graisse}"
            cartes.append(f'''<figure class="mq-police">
  <p class="mq-police__aa" style="font-family:'{famille}';font-weight:{graisse}">Aa</p>
  <p class="mq-police__exemple" style="font-family:'{famille}';font-weight:{graisse}">{h(exemple)}</p>
  <figcaption><strong>{famille} {graisse}</strong><span>{emploi}</span>
    <span>{glyphes.get(cle, "?")} glyphes · Apache 2.0</span></figcaption>
</figure>''')
        cartes.append(f'''<figure class="mq-police mq-police--reference">
  <p class="mq-police__aa" style="font-family:'Impact Label'">Aa</p>
  <p class="mq-police__exemple" style="font-family:'Impact Label'">DEAD BY DAYLIGHT</p>
  <figcaption><strong>Impact Label</strong><span>Titres du site officiel</span>
    <span class="mq-alerte">Référence seulement : aucune licence publiée</span></figcaption>
</figure>''')
        return f'<div class="mq-polices">{"".join(cartes)}</div>'

    # --- Formes et mesures -----------------------------------------------------------------------

    def formes_html(self) -> str:
        espaces = "".join(f'<li><span class="mq-barre-espace" style="width:var(--{t["name"]})"></span>'
                          f'<code>{t["name"]}</code><span>{t["value"]}</span></li>'
                          for t in self.jetons["spacing"]["tokens"] if t["name"].startswith("espace"))
        ombres = "".join(f'<li><span class="mq-ombre" style="box-shadow:var(--{t["name"]})"></span><code>{t["name"]}</code></li>'
                         for t in self.jetons["shadow"]["tokens"] if t["name"] != "ombre-focus")
        return f'''<div class="mq-formes">
  <figure class="mq-forme"><div class="mq-forme__biseau"></div><figcaption><code>biseau</code> étiquettes, puces, barre de titre</figcaption></figure>
  <figure class="mq-forme"><div class="mq-forme__losange"></div><figcaption><code>losange</code> compétence sans icône</figcaption></figure>
  <figure class="mq-forme"><div class="mq-forme__rayons"><span style="border-radius:var(--rayon-nul)"></span><span style="border-radius:var(--rayon-media)"></span><span style="border-radius:var(--rayon-rond)"></span></div>
    <figcaption><code>rayon-nul</code> partout · <code>rayon-media</code> vignettes · <code>rayon-rond</code> offrande</figcaption></figure>
  <figure class="mq-forme"><div class="mq-forme__focus"><button class="pr-btn pr-btn--principal mq-focus" type="button">Focus clavier</button></div>
    <figcaption><code>focus</code> 2 px décalé de 2 px + <code>ombre-focus</code></figcaption></figure>
</div>
<div class="mq-mesures"><div><h3 class="mq-h3">Espacements · pas de 4 px</h3><ul class="mq-espaces">{espaces}</ul>
  <p class="mq-intro">Cible tactile : <code>cible-tactile</code> 44 px. Colonne de lecture bureau : <code>largeur-lecture</code> 720 px.</p></div>
  <div><h3 class="mq-h3">Ombres</h3><ul class="mq-ombres">{ombres}</ul></div></div>'''

    # --- Composants ------------------------------------------------------------------------------

    def composants_html(self) -> str:
        f = self.fonds
        pictos = {"tueur": f.original("02-interface/pictogrammes/killer-icon.png"),
                  "survivant": f.original("02-interface/pictogrammes/survivor-icon.png")}
        icones = "".join(f'<figure class="pr-figure">{image(f.original(chemin), "", classe)}<figcaption class="pr-legende">{legende}</figcaption></figure>'
                         for chemin, classe, legende in (
                             ("04-perks/tueurs/the-trapper/brutal-strength.png", "pr-icone", "Compétence"),
                             ("04-perks/survivants/ada-wong/low-profile.png", "pr-icone pr-icone--choisie", "Choisie"),
                             ("05-pouvoirs/the-trapper/bear-trap.png", "pr-icone", "Pouvoir"),
                             ("03-personnages/tueurs/the-trapper/portrait.png", "pr-icone pr-icone--portrait", "Tueur"),
                             ("03-personnages/survivants/meg-thomas/portrait.png", "pr-icone pr-icone--portrait", "Survivant")))
        vides = "".join(f'<figure class="pr-figure"><span class="pr-vide pr-vide--{cle}" aria-hidden="true">{ini}</span>'
                        f'<figcaption class="pr-legende">{legende}</figcaption></figure>'
                        for cle, ini, legende in (("competence", "?", "Sans icône"), ("addon", "BC", "Add-on"),
                                                  ("objet", "FL", "Objet"), ("offrande", "BP", "Offrande")))
        cartes = [
            ("Bouton", '<button class="pr-btn pr-btn--principal" type="button">Voir le récap</button>'
                       '<button class="pr-btn pr-btn--secondaire" type="button">Changer la période</button>'
                       '<button class="pr-btn pr-btn--discret" type="button">Vue chronologique</button>'
                       '<button class="pr-btn pr-btn--principal" type="button" disabled>Hors ligne</button>'),
            ("Sélecteur de rôle", selecteur_role("tueur", pictos) + selecteur_role("survivant", pictos)),
            ("Étiquette de patch", "".join(patch(c) for c in PATCHS)),
            ("Badge de nature", "".join(nature(c) for c in NATURES)),
            ("Barre de filtres, filtres actifs", barre_filtres("Nature", ["Ajout", "Buff", "Nerf", "Refonte"], {"Buff", "Nerf"},
                                                               "<strong>12</strong> changements")),
            ("Champ de recherche", '<label class="pr-champ"><span class="pr-champ__libelle">Rechercher un élément</span>'
                                   '<span class="pr-champ__boite"><input type="search" placeholder="Compétence, tueur, map, mécanique…">'
                                   f'{icone("loupe", "pr-champ__icone")}</span></label>'),
            ("Icône d'élément", f'<div class="mq-flux">{icones}</div><div class="mq-flux">{vides}</div>'),
            ("Référence source", '<figure class="pr-ref"><figcaption class="pr-ref__chemin"><span class="pr-version">10.4.0</span>'
                                 '<span class="pr-legende">Survivor Perks › Sprint Burst</span></figcaption>'
                                 '<blockquote class="pr-ref__texte" lang="en">Sprint Burst: Increased the Exhausted duration to 60 seconds.</blockquote>'
                                 f'{source("Lire la note d’origine")}</figure>'),
        ]
        return '<div class="mq-composants">' + "".join(
            f'<section class="mq-composant"><h3 class="mq-h3">{titre}</h3><div class="mq-composant__corps">{corps}</div></section>'
            for titre, corps in cartes) + "</div>"
