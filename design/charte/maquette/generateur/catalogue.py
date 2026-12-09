"""Catalogue détaillé du fonds trié : synthèse par famille, puis chaque visuel en vignette avec ses mesures."""
from __future__ import annotations

import unicodedata
from collections import Counter, defaultdict
from html import escape as h
from statistics import median

from briques import date_courte, image
from fonds import Fonds, Visuel

FAMILLES = (
    ("01-polices/", "polices", "Polices", "Titres et texte ; Impact Label en référence seulement"),
    ("02-interface/", "interface", "Interface", "Pictogrammes de rôle, formes, cadres, textures et fonds du site"),
    ("03-personnages/", "personnages", "Personnages", "Fiche élément, cartes de changement, nouveau contenu"),
    ("04-perks/", "competences", "Compétences", "Cartes de changement, grilles de fiche, nouveau contenu"),
    ("05-pouvoirs/", "pouvoirs", "Pouvoirs", "Fiche d'un tueur, cartes de changement"),
    ("06-maps/", "maps", "Maps", "Fiche d'une map, changements de map"),
    ("07-chapitres/", "chapitres", "Chapitres", "Chronologie, nouveau contenu, fiche patch"),
    ("08-mises-a-jour/", "mises-a-jour", "Mises à jour", "Illustration d'un patch sans key art (à confirmer)"),
    ("90-references/", "references", "Références", "Consultation seulement : jamais comme marque de l'application"),
)
SOUS_DOSSIERS_INTERFACE = (
    ("pictogrammes", "Rôle et difficulté, toujours à côté de leur libellé."),
    ("formes", "Modèles des formes CSS de la charte (biseau, pastille)."),
    ("cadres", "Cadres de mise en avant, fiche élément sur bureau."),
    ("textures", "Coups de pinceau et grains, décor seulement."),
    ("fonds", "Fonds de section et brouillard, sous voile ou dégradé."),
    ("illustrations", "Illustrations génériques du site."),
    ("plateformes", "Boutiques du jeu, pour désigner une plateforme."),
)


def _cle_recherche(*morceaux: str) -> str:
    texte = " ".join(m for m in morceaux if m).lower()
    return "".join(c for c in unicodedata.normalize("NFD", texte) if unicodedata.category(c) != "Mn")


def _poids(octets: int) -> str:
    return f"{octets / 1e6:.1f} Mo".replace(".", ",") if octets >= 1e6 else f"{max(1, round(octets / 1e3))} ko"


def _mesures(v: Visuel) -> str:
    taille = f"{v.largeur}×{v.hauteur} · " if v.largeur else ""
    return f"{taille}{v.format} · {_poids(v.taille)}"


def _nom(v: Visuel) -> str:
    """Nom affiché ; l'index garde le slug quand le site ne donne pas de nom propre."""
    return v.sujet.replace("-", " ").title() if v.sujet == v.sous_dossier else v.sujet


def _role(v: Visuel) -> str:
    return {"killer": "tueur", "survivor": "survivant"}.get(v.role) or (
        "tueur" if "/tueurs/" in f"/{v.relatif}" else "survivant" if "/survivants/" in f"/{v.relatif}" else "")


class Catalogue:
    def __init__(self, fonds: Fonds):
        self.f = fonds

    def tuile(self, v: Visuel, legende: str, classe: str = "", detail: str = "") -> str:
        q = _cle_recherche(v.relatif, v.sujet, v.element, legende)
        return (f'<a class="mq-tuile {classe}" href="{self.f.original(v)}" target="_blank" rel="noopener" data-q="{h(q)}" '
                f'title="{h(v.relatif)}"><span class="mq-tuile__img">{image(self.f.vignette(v), legende)}</span>'
                f'<span class="mq-tuile__nom">{h(legende)}</span><span class="mq-tuile__detail">{h(detail or _mesures(v))}</span></a>')

    # --- Synthèse --------------------------------------------------------------------------------

    def _dimensions(self, visuels: list[Visuel]) -> str:
        tailles = Counter((v.largeur, v.hauteur) for v in visuels if v.largeur)
        if not tailles:
            return "vectoriel" if any(v.format == "svg" for v in visuels) else "—"
        (l, ht), n = tailles.most_common(1)[0]
        if n >= len(visuels) * 0.6:
            return f"{l}×{ht}"
        largeurs = [v.largeur for v in visuels if v.largeur]
        return f"{min(largeurs)} à {max(largeurs)} px de large (médiane {int(median(largeurs))})"

    def synthese(self) -> str:
        lignes, total_n, total_o = [], 0, 0
        for prefixe, ancre, titre, emploi in FAMILLES:
            visuels = self.f.famille(prefixe)
            n, octets = len(visuels), sum(v.taille for v in visuels)
            total_n, total_o = total_n + n, total_o + octets
            formats = " · ".join(f"{fmt} {c}" for fmt, c in Counter(v.format for v in visuels).most_common())
            lignes.append(f'<tr><th scope="row"><a href="#{ancre}">{titre}</a><code>{prefixe}</code></th><td class="mq-nombre">{n}</td>'
                          f'<td class="mq-nombre">{_poids(octets)}</td><td>{formats}</td><td>{self._dimensions(visuels)}</td><td>{emploi}</td></tr>')
        return f'''<div class="mq-table-defile"><table class="mq-table">
  <thead><tr><th scope="col">Famille</th><th scope="col">Fichiers</th><th scope="col">Poids</th><th scope="col">Formats</th><th scope="col">Dimensions</th><th scope="col">Emploi dans l'application</th></tr></thead>
  <tbody>{"".join(lignes)}</tbody>
  <tfoot><tr><th scope="row">Total</th><td class="mq-nombre">{total_n}</td><td class="mq-nombre">{_poids(total_o)}</td><td colspan="3">Originaux dans <code>F:\\Git\\dbd-assets\\assets</code> · vignettes WebP dans <code>vignettes\\</code> · index <code>index\\assets.csv</code></td></tr></tfoot>
</table></div>'''

    # --- Familles --------------------------------------------------------------------------------

    def _section(self, ancre: str, titre: str, prefixe: str, intro: str, corps: str, filtres: str = "") -> str:
        visuels = self.f.famille(prefixe)
        return f'''<section class="mq-famille" id="{ancre}" data-groupe>
  <header class="mq-famille__tete"><h3 class="mq-h2">{titre}</h3><span class="mq-famille__compte">{len(visuels)} fichiers · {_poids(sum(v.taille for v in visuels))}</span></header>
  <p class="mq-intro">{intro}</p>{filtres}{corps}
</section>'''

    def polices(self) -> str:
        lignes = "".join(f'<tr data-q="{h(_cle_recherche(v.relatif))}"><td><code>{h(v.relatif)}</code></td><td>{_poids(v.taille)}</td>'
                         f'<td>{"référence, licence absente" if "impact" in v.relatif else "Apache 2.0, retenue"}</td></tr>'
                         for v in self.f.famille("01-polices/"))
        corps = (f'<div class="mq-table-defile"><table class="mq-table mq-table--compacte"><thead><tr><th>Fichier</th><th>Poids</th>'
                 f'<th>Statut</th></tr></thead><tbody>{lignes}</tbody></table></div>')
        return self._section("polices", "Polices", "01-polices/",
                             "Sous-ensembles WOFF2 de 234 glyphes servis par le site ; spécimens dans la section Charte.", corps)

    def interface(self) -> str:
        groupes = self.f.par_dossier("02-interface/")
        blocs = []
        for dossier, intro in SOUS_DOSSIERS_INTERFACE:
            visuels = sorted(groupes.get(f"02-interface/{dossier}", []), key=lambda v: v.nom)
            if not visuels:
                continue
            tuiles = "".join(self.tuile(v, v.base, "mq-tuile--damier") for v in visuels)
            blocs.append(f'<div class="mq-sous-famille" data-groupe><h4 class="mq-h4">{dossier} <span>{len(visuels)}</span></h4>'
                         f'<p class="mq-intro">{intro}</p><div class="mq-grille mq-grille--moyenne">{tuiles}</div></div>')
        return self._section("interface", "Interface", "02-interface/",
                             "Éléments d'habillage du site. Sur damier : la transparence est visible.", "".join(blocs))

    def personnages(self) -> str:
        cartes = []
        for dossier, visuels in sorted(self.f.par_dossier("03-personnages/").items(), key=lambda kv: kv[0].rsplit("/", 1)[1]):
            portrait = next((v for v in visuels if v.base == "portrait"), visuels[0])
            role = _role(portrait)
            fichiers = "".join(f'<li><a href="{self.f.original(v)}" target="_blank" rel="noopener">{v.base}</a>'
                               f'<span>{_mesures(v)}</span></li>' for v in sorted(visuels, key=lambda v: v.nom))
            sortie = f" · {date_courte(portrait.sortie)}" if portrait.sortie else ""
            q = _cle_recherche(portrait.sujet, dossier, role)
            cartes.append(f'''<article class="mq-perso" data-role="{role}" data-q="{h(q)}">
  <a class="mq-perso__portrait" href="{self.f.original(portrait)}" target="_blank" rel="noopener">{image(self.f.vignette(portrait), portrait.sujet)}</a>
  <div class="mq-perso__texte"><p class="mq-nom" lang="en">{h(portrait.sujet)}</p>
    <p class="pr-legende"><span class="mq-pastille mq-pastille--{role}">{"Tueur" if role == "tueur" else "Survivant"}</span>{sortie}</p>
    <ul class="mq-fichiers">{fichiers}</ul></div>
</article>''')
        tueurs = sum(1 for c in cartes if 'data-role="tueur"' in c)
        return self._section("personnages", "Personnages", "03-personnages/",
                             f"{len(cartes)} personnages ({tueurs} tueurs, {len(cartes) - tueurs} survivants) : portrait carré à fond de rôle, "
                             "rendu plein pied, fond de fiche, parfois une variante.",
                             f'<div class="mq-grille mq-grille--persos">{"".join(cartes)}</div>', self._filtre_role())

    def competences(self) -> str:
        cartes = []
        for dossier, visuels in sorted(self.f.par_dossier("04-perks/").items(), key=lambda kv: kv[0].rsplit("/", 1)[1]):
            proprietaire, role = visuels[0].sujet or "Compétences communes", _role(visuels[0])
            tuiles = "".join(self.tuile(v, v.element or v.base, "mq-tuile--perk", f"{v.largeur}×{v.hauteur}")
                             for v in sorted(visuels, key=lambda v: v.nom))
            cartes.append(f'<article class="mq-proprio" data-role="{role}" data-groupe><h4 class="mq-proprio__nom" lang="en">'
                          f'<span class="mq-pastille mq-pastille--{role}">{"T" if role == "tueur" else "S"}</span>{h(proprietaire)}</h4>'
                          f'<div class="mq-grille mq-grille--perks">{tuiles}</div></article>')
        return self._section("competences", "Compétences", "04-perks/",
                             "Icônes en losange, 256 ou 243 px selon le lot d'export ; la couleur du fond en dépend aussi et ne signifie rien.",
                             f'<div class="mq-grille mq-grille--proprios">{"".join(cartes)}</div>', self._filtre_role())

    def pouvoirs(self) -> str:
        visuels = sorted(self.f.famille("05-pouvoirs/"), key=lambda v: v.dossier)
        tuiles = "".join(self.tuile(v, v.element or v.base, "mq-tuile--perk", f"{v.sujet} · {_mesures(v)}") for v in visuels)
        return self._section("pouvoirs", "Pouvoirs", "05-pouvoirs/",
                             "Un pouvoir par tueur ; certains sont des GIF animés (vignette : première image).",
                             f'<div class="mq-grille mq-grille--perks">{tuiles}</div>')

    def maps(self) -> str:
        cartes = []
        for dossier, visuels in sorted(self.f.par_dossier("06-maps/").items()):
            visuels.sort(key=lambda v: v.nom)
            principale, autres = visuels[0], visuels[1:]
            vues = "".join(f'<a href="{self.f.original(v)}" target="_blank" rel="noopener" title="{v.base} · {_mesures(v)}">'
                           f'{image(self.f.vignette(v), v.base)}</a>' for v in autres)
            chapitre = f" · {h(principale.chapitre)}" if principale.chapitre else ""
            cartes.append(f'''<article class="mq-map" data-q="{h(_cle_recherche(principale.sujet, principale.chapitre, dossier))}">
  <a class="mq-map__visuel" href="{self.f.original(principale)}" target="_blank" rel="noopener">{image(self.f.vignette(principale), _nom(principale))}</a>
  <div class="mq-map__texte"><p class="mq-nom" lang="en">{h(_nom(principale))}</p><p class="pr-legende">{len(visuels)} vues{chapitre}</p>
    <p class="mq-tuile__detail">{_mesures(principale)}</p></div>
  {f'<div class="mq-map__vues">{vues}</div>' if vues else ""}
</article>''')
        return self._section("maps", "Maps", "06-maps/", f"{len(cartes)} maps, chacune avec ses vues numérotées.",
                             f'<div class="mq-grille mq-grille--maps">{"".join(cartes)}</div>')

    def chapitres(self) -> str:
        groupes = self.f.par_dossier("07-chapitres/")
        cartes = []
        for dossier, visuels in sorted(groupes.items(), key=lambda kv: float(kv[0].split("/")[1].split("-")[0]), reverse=True):
            par_base = {v.base: v for v in visuels}
            keyart, logo = par_base.get("keyart"), par_base.get("logo")
            ref = keyart or logo
            logo_html = (f'<a class="mq-chapitre__logo" href="{self.f.original(logo)}" target="_blank" rel="noopener">'
                         f'{image(self.f.vignette(logo), "logo")}</a>' if logo and keyart else "")
            cartes.append(f'''<article class="mq-chapitre" data-q="{h(_cle_recherche(ref.sujet, dossier))}">
  <a class="mq-chapitre__visuel" href="{self.f.original(ref)}" target="_blank" rel="noopener">{image(self.f.vignette(ref), ref.sujet)}</a>{logo_html}
  <div class="mq-chapitre__texte"><p class="pr-legende">Chapitre {h(ref.chapitre or dossier.split("/")[1].split("-")[0])}{" · " + date_courte(ref.sortie) if ref.sortie else ""}</p>
    <p class="mq-nom" lang="en">{h(ref.sujet)}</p><p class="mq-tuile__detail">{" · ".join(f"{v.base} {_mesures(v)}" for v in sorted(visuels, key=lambda v: v.nom))}</p></div>
</article>''')
        return self._section("chapitres", "Chapitres", "07-chapitres/",
                             f"{len(cartes)} chapitres, du plus récent au plus ancien : key art 16:9 et logo.",
                             f'<div class="mq-grille mq-grille--chapitres">{"".join(cartes)}</div>')

    def mises_a_jour(self) -> str:
        par_annee: dict[str, list[str]] = defaultdict(list)
        for dossier, visuels in sorted(self.f.par_dossier("08-mises-a-jour/").items(), reverse=True):
            nom_dossier = dossier.split("/")[1]
            iso = nom_dossier[:10]
            for v in sorted(visuels, key=lambda v: v.nom):
                par_annee[iso[:4]].append(self.tuile(v, v.sujet.strip() or nom_dossier[11:], "mq-tuile--article",
                                                     f"{date_courte(iso)} · {v.base} · {_mesures(v)}"))
        blocs = "".join(f'<div class="mq-sous-famille" data-groupe><h4 class="mq-h4">{annee} <span>{len(t)}</span></h4>'
                        f'<div class="mq-grille mq-grille--articles">{"".join(t)}</div></div>'
                        for annee, t in sorted(par_annee.items(), reverse=True))
        return self._section("mises-a-jour", "Mises à jour", "08-mises-a-jour/",
                             "En-têtes des articles « updates » du site, groupés par année.", blocs)

    def references(self) -> str:
        visuels = sorted(self.f.famille("90-references/"), key=lambda v: v.nom)
        tuiles = "".join(self.tuile(v, v.base, "mq-tuile--damier") for v in visuels)
        return self._section("references", "Références", "90-references/",
                             '<strong class="mq-alerte">Ne jamais employer comme logo, icône ou écran de lancement de l\'application.</strong> '
                             "Identité officielle (favicons, icônes, logo Behaviour) gardée pour consultation.",
                             f'<div class="mq-grille mq-grille--moyenne">{tuiles}</div>')

    @staticmethod
    def _filtre_role() -> str:
        return ('<div class="mq-filtre-role" role="group" aria-label="Rôle">'
                '<button class="pr-puce" type="button" data-role-filtre="" aria-pressed="true">Tous</button>'
                '<button class="pr-puce" type="button" data-role-filtre="tueur" aria-pressed="false">Tueurs</button>'
                '<button class="pr-puce" type="button" data-role-filtre="survivant" aria-pressed="false">Survivants</button></div>')

    def html(self) -> str:
        sections = (self.polices(), self.interface(), self.personnages(), self.competences(), self.pouvoirs(),
                    self.maps(), self.chapitres(), self.mises_a_jour(), self.references())
        return f'''{self.synthese()}
<div class="mq-outils" role="search">
  <label class="pr-champ mq-outils__champ"><span class="pr-champ__libelle">Filtrer le fonds</span>
    <span class="pr-champ__boite"><input type="search" id="mq-filtre" placeholder="Nom, personnage, map, chapitre, dossier…"></span></label>
  <p class="pr-compte" id="mq-compte" aria-live="polite"></p>
</div>
{"".join(sections)}'''
