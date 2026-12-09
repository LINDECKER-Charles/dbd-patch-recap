"""Écrans mobiles de la maquette (390 × 844) et leurs états.

Personnages, chapitres, compétences, pouvoirs et dates de sortie viennent du fonds trié ;
numéros de version et textes des changements sont des exemples.
"""
from __future__ import annotations

from html import escape as h

from briques import (barre_filtres, carte_changement, date_courte, en_tete_categorie, icone, image, nature,
                     patch, selecteur_role, source)
from fonds import Fonds, Visuel

ONGLETS = (("recap", "recap", "Récap"), ("chrono", "chrono", "Chronologie"), ("recherche", "loupe", "Recherche"))
NOTE_DONNEES = "Personnages, chapitres, icônes et dates de sortie : réels. Versions et textes des changements : exemples."


def _trouver(fonds: Fonds, dossier: str, base: str) -> Visuel:
    for v in fonds.famille(dossier + "/"):
        if v.dossier == dossier and v.base == base:
            return v
    raise KeyError(f"{dossier}/{base}.* absent du fonds trié")


def barre_onglets(actif: str) -> str:
    liens = []
    for cle, ico, libelle in ONGLETS:
        courant = ' aria-current="page"' if cle == actif else ""
        liens.append(f'<a class="mq-onglet" href="#"{courant}>{icone(ico, "mq-onglet__ico")}<span>{libelle}</span></a>')
    return f'<nav class="mq-onglets" aria-label="Navigation principale">{"".join(liens)}</nav>'


def telephone(titre: str, archetype: str, note: str, contenu: str, onglet: str | None = None,
              hauteur: int = 844) -> str:
    onglets = barre_onglets(onglet) if onglet else ""
    return f'''<figure class="mq-tel-fig">
  <div class="mq-tel" style="--mq-tel-h:{hauteur}px">
    <div class="mq-tel__statut" aria-hidden="true"><span>9:41</span><span class="mq-tel__capteurs"></span><span>5G ▮▮▮</span></div>
    <div class="mq-tel__ecran{" mq-tel__ecran--onglets" if onglets else ""}">{contenu}</div>
    {onglets}
  </div>
  <figcaption class="mq-tel-fig__legende"><strong>{h(titre)}</strong><span class="mq-archetype">{h(archetype)}</span><p>{note}</p></figcaption>
</figure>'''


def barre_app(titre: str, retour: bool = False, action: str = "") -> str:
    bouton_retour = (f'<button class="mq-barre__bouton" type="button" aria-label="Retour">{icone("retour")}</button>'
                     if retour else "")
    return f'<header class="mq-barre">{bouton_retour}<h1 class="mq-barre__titre">{h(titre)}</h1>{action}</header>'


class Ecrans:
    def __init__(self, fonds: Fonds):
        self.f = fonds
        self.pictos = {"tueur": fonds.original("02-interface/pictogrammes/killer-icon.png"),
                       "survivant": fonds.original("02-interface/pictogrammes/survivor-icon.png")}
        self.trapper = fonds["03-personnages/tueurs/the-trapper/portrait.png"]
        self.terrifier = fonds["03-personnages/tueurs/the-terrifier/portrait.png"]
        self.sienna = fonds["03-personnages/survivants/sienna-shaw/portrait.png"]
        self.chapitre = _trouver(fonds, "07-chapitres/47-terrifier", "keyart")
        self.chapitre_precedent = _trouver(fonds, "07-chapitres/46-chorus-of-sin", "keyart")
        self.bag_of_toys = fonds["05-pouvoirs/the-terrifier/bag-of-toys.png"]
        self.bear_trap = fonds["05-pouvoirs/the-trapper/bear-trap.png"]

    def _perk(self, chemin: str) -> Visuel:
        return self.f["04-perks/" + chemin + ".png"]

    # --- Récap -----------------------------------------------------------------------------------

    def _nouveau_contenu(self) -> str:
        perks = [self._perk(p) for p in ("tueurs/the-terrifier/funny-business", "tueurs/the-terrifier/kill-spree",
                                         "tueurs/the-terrifier/laughingstock", "survivants/sienna-shaw/best-gift-ever",
                                         "survivants/sienna-shaw/shared-trauma", "survivants/sienna-shaw/valkyrie-s-rage")]
        icones = "".join(f'<li title="{h(p.element)}">{image(self.f.original(p), p.element, "mq-perk")}</li>' for p in perks)
        personnages = [(self.terrifier, "Tueur", f"pouvoir {self.bag_of_toys.element}"),
                       (self.sienna, "Survivant", "3 compétences")]
        lignes = "".join(
            f'<li class="mq-ligne">{image(self.f.original(v), "", "mq-ligne__img mq-portrait")}'
            f'<div class="mq-ligne__texte"><p class="pr-change__type">{role} · {h(detail)}</p>'
            f'<p class="mq-nom" lang="en">{h(v.sujet)}</p></div>{nature("ajout")}</li>'
            for v, role, detail in personnages)
        return f'''<article class="mq-nouveau">
  <div class="mq-nouveau__visuel">
    {image(self.f.original(self.chapitre), "", "mq-nouveau__keyart", paresseuse=False)}
    <div class="mq-nouveau__titre">{patch("chapitre")}<h3 class="mq-nouveau__nom" lang="en">{h(self.chapitre.sujet)}</h3>
      <p class="pr-legende">Chapitre {h(self.chapitre.chapitre)} · {date_courte(self.chapitre.sortie)}</p></div>
  </div>
  <ul class="mq-liste">{lignes}</ul>
  <div class="mq-nouveau__perks"><p class="pr-legende">6 nouvelles compétences</p><ul class="mq-rangee">{icones}</ul></div>
</article>'''

    def _en_tete_recap(self, date: str, bilan: str, legende: str = "Depuis votre dernière partie") -> str:
        return f'''<section class="pr-recap mq-recap">
  <p class="pr-legende">{legende}</p>
  <h1 class="pr-recap__titre">{date}</h1>
  <p class="pr-recap__bilan">{bilan}</p>
  <div class="pr-recap__actions">
    <button class="pr-btn pr-btn--secondaire" type="button">{icone("calendrier")}Changer la période</button>
    <button class="pr-btn pr-btn--discret" type="button">Vue chronologique</button>
  </div>
</section>'''

    def _carte_trapper(self) -> str:
        return carte_changement(
            self.f.original(self.trapper), "Tueur · pouvoir Bear Trap", "The Trapper", ["buff"], "chapitre",
            "Bear Trap: Reduced the time to set a trap to 2 seconds (was 2.5 seconds).",
            "10.4.0 · Killers › The Trapper", portrait=True)

    def recap(self) -> str:
        cartes_perks = "".join([
            carte_changement(self.f.original(self._perk("survivants/meg-thomas/sprint-burst")), "Compétence · Meg Thomas",
                             "Sprint Burst", ["nerf"], "chapitre",
                             "Increased the Exhausted duration to 60 seconds (was 40 seconds).",
                             "10.4.0 · Survivor Perks", "Modifiée 2 fois sur la période"),
            carte_changement(self.f.original(self._perk("tueurs/the-trapper/brutal-strength")), "Compétence · The Trapper",
                             "Brutal Strength", ["buff"], "hotfix",
                             "Increased the action speed bonus for breaking pallets to 25%.", "10.3.1 · Killer Perks"),
        ])
        contenu = f'''{barre_app("Récap")}
{self._en_tete_recap("15 sept. 2026", "<strong>4</strong> patchs · <strong>42</strong> changements · <strong>11</strong> compétences touchées")}
<div class="mq-pile">
  {selecteur_role("tous", self.pictos)}
  {barre_filtres("Nature", ["Ajout", "Buff", "Nerf", "Refonte", "Retrait"], set(), "<strong>42</strong> changements")}
  <section class="mq-categorie">{en_tete_categorie("Nouveau contenu", 9)}{self._nouveau_contenu()}</section>
  <section class="mq-categorie">{en_tete_categorie("Tueurs", 4)}{self._carte_trapper()}</section>
  <section class="mq-categorie">{en_tete_categorie("Compétences", 11)}<div class="mq-cartes">{cartes_perks}</div></section>
  <button class="mq-repli" type="button" aria-expanded="false"><span>Correctifs</span><span class="pr-section__compte">17</span>{icone("bas")}</button>
</div>'''
        return telephone("Récap", "Point de situation",
                         "La période et son bilan d'abord ; catégories dans l'ordre du cadrage, correctifs repliés. " + NOTE_DONNEES,
                         contenu, "recap")

    # --- Chronologie -----------------------------------------------------------------------------

    def _jalon(self, version: str, iso: str, type_patch: str, nom: str, resume: str, visuel: Visuel | None = None) -> str:
        modificateur = {"chapitre": " pr-chrono__item--chapitre", "ptb": " pr-chrono__item--ptb"}.get(type_patch, "")
        illustration = image(self.f.original(visuel), "", "pr-chrono__visuel") if visuel else ""
        return f'''<li class="pr-chrono__item{modificateur}">
  <div class="pr-chrono__date"><span class="pr-version">{version}</span><time datetime="{iso}">{date_courte(iso)}</time></div>
  <div class="pr-chrono__corps">{illustration}{patch(type_patch)}<h3 class="pr-chrono__nom">{nom}</h3><p class="pr-chrono__resume">{h(resume)}</p></div>
</li>'''

    def chronologie(self) -> str:
        mois = [
            ("Décembre 2026", [self._jalon("10.4.1", "2026-12-02", "hotfix", "Correctifs", "6 changements · tueurs, interface")]),
            ("Novembre 2026", [self._jalon("10.4.0", self.chapitre.sortie, "chapitre", f'<span lang="en">{h(self.chapitre.sujet)}</span>',
                                           "Nouveau tueur, nouvelle survivante · 31 changements", self.chapitre)]),
            ("Octobre 2026", [self._jalon("10.3.2", "2026-10-14", "bugfix", "Correctifs", "9 changements · maps, compétences")]),
            ("Septembre 2026", [self._jalon("10.3.1", "2026-09-23", "hotfix", "Correctifs", "4 changements · compétences")]),
        ]
        avant = [("Août 2026", [self._jalon("10.3.0", self.chapitre_precedent.sortie, "chapitre",
                                             f'<span lang="en">{h(self.chapitre_precedent.sujet)}</span>',
                                             "Nouveau tueur, nouvelle survivante · 38 changements", self.chapitre_precedent)])]
        bloc = lambda groupes: "".join(f'<h2 class="mq-mois">{m}</h2><ol class="pr-chrono">{"".join(j)}</ol>' for m, j in groupes)
        contenu = f'''{barre_app("Chronologie")}
<div class="mq-pile">
  {barre_filtres("Type de patch", ["Chapitre", "Mi-chapitre", "Hotfix", "Bugfix", "Backend"], set(), "<strong>5</strong> patchs · PTB masquées")}
  <div class="mq-journal">{bloc(mois)}
    <p class="mq-repere"><span>Votre dernière partie</span>15 sept. 2026</p>
    {bloc(avant)}
  </div>
</div>'''
        return telephone("Chronologie", "Journal",
                         "Une version par ligne, groupée par mois ; la dernière partie mémorisée marque la frontière du récap. "
                         + NOTE_DONNEES, contenu, "chrono")

    # --- Fiche élément ---------------------------------------------------------------------------

    def fiche(self) -> str:
        fond = self.f.original("03-personnages/tueurs/the-trapper/fond.png")
        rendu = self.f.original("03-personnages/tueurs/the-trapper/rendu.png")
        perks = [self._perk("tueurs/the-trapper/" + p) for p in ("unnerving-presence", "brutal-strength", "agitation")]
        grille = "".join(f'<li>{image(self.f.original(p), "", "mq-perk")}<span lang="en">{h(p.element)}</span></li>' for p in perks)
        historique = [
            ("10.4.0", "2026-11-24", "buff", "Bear Trap: Reduced the time to set a trap to 2 seconds (was 2.5 seconds)."),
            ("10.3.1", "2026-09-23", "correctif", "Fixed an issue where traps could be disarmed through walls."),
            ("9.4.0", "2025-12-02", "refonte", "Agitation: Now also increases Terror Radius while carrying a Survivor by 12 metres."),
        ]
        lignes = "".join(f'''<li class="mq-histo">
  <div class="mq-histo__tete"><span class="pr-version">{v}</span><time datetime="{iso}">{date_courte(iso)}</time>{nature(n)}</div>
  <p lang="en">{h(texte)}</p>{source(v + " · Killers › The Trapper")}
</li>''' for v, iso, n, texte in historique)
        contenu = f'''{barre_app("Fiche", retour=True)}
<section class="mq-fiche__hero" style="background-image:url('{fond}')">
  {image(rendu, "", "mq-fiche__rendu", paresseuse=False)}
</section>
<div class="mq-pile">
  <div class="mq-fiche__entete">
    <p class="pr-legende"><span class="mq-pastille mq-pastille--tueur">Tueur</span> Disponible depuis le {date_courte(self.trapper.sortie)}</p>
    <h1 class="mq-titre-page" lang="en">{h(self.trapper.sujet)}</h1>
    <p class="pr-compte"><strong>2</strong> changements depuis votre dernière partie</p>
  </div>
  <section><h2 class="pr-legende mq-sous-titre">Pouvoir</h2>
    <div class="mq-ligne mq-ligne--carte">{image(self.f.original(self.bear_trap), "", "mq-ligne__img")}
      <div class="mq-ligne__texte"><p class="mq-nom" lang="en">{h(self.bear_trap.element)}</p><p class="pr-change__type">Modifié le 24 nov. 2026</p></div>{nature("buff")}</div>
  </section>
  <section><h2 class="pr-legende mq-sous-titre">Compétences</h2><ul class="mq-grille-perks">{grille}</ul></section>
  <section>{en_tete_categorie("Historique", 3)}<ol class="mq-historique">{lignes}</ol></section>
</div>'''
        return telephone("Fiche élément", "Liste-détail · détail plein écran",
                         "Ouverte depuis la recherche ou une carte ; l'historique cite chaque source. " + NOTE_DONNEES,
                         contenu, "recherche")

    # --- Recherche -------------------------------------------------------------------------------

    def recherche(self) -> str:
        surligne = lambda texte: texte.replace("Trap", "<mark>Trap</mark>").replace("trap", "<mark>trap</mark>")
        elements = [(self.f.original(self.trapper), "The Trapper", "Tueur · 3 changements", True),
                    (self.f.original(self.bear_trap), "Bear Trap", "Pouvoir · The Trapper", False)]
        lignes_elements = "".join(
            f'<li><a class="mq-resultat" href="#">{image(url, "", "mq-resultat__img" + (" mq-portrait" if portrait else ""))}'
            f'<span class="mq-resultat__texte"><span class="mq-nom" lang="en">{surligne(h(nom))}</span>'
            f'<span class="pr-change__type">{h(detail)}</span></span>{icone("chevron")}</a></li>'
            for url, nom, detail, portrait in elements)
        changements = [("10.4.0", "buff", "Bear Trap: Reduced the time to set a trap to 2 seconds."),
                       ("10.3.1", "correctif", "Fixed an issue where traps could be disarmed through walls."),
                       ("9.1.0", "nerf", "Trapper's Iridescent Stone add-on now arms a trap every 40 seconds.")]
        lignes_changements = "".join(
            f'<li><a class="mq-resultat mq-resultat--texte" href="#"><span class="pr-version">{v}</span>'
            f'<span class="mq-resultat__texte">{nature(n)}<span lang="en">{surligne(h(t))}</span></span>{icone("chevron")}</a></li>'
            for v, n, t in changements)
        contenu = f'''{barre_app("Recherche")}
<div class="mq-pile">
  <label class="pr-champ"><span class="pr-champ__libelle">Rechercher un élément</span>
    <span class="pr-champ__boite"><input type="search" value="trap" aria-describedby="aide-recherche">{icone("loupe", "pr-champ__icone")}</span></label>
  <p class="pr-champ__aide" id="aide-recherche">Les anciens noms fonctionnent aussi.</p>
  <section><h2 class="pr-legende mq-sous-titre">Éléments · 2</h2><ul class="mq-resultats">{lignes_elements}</ul></section>
  <section><h2 class="pr-legende mq-sous-titre">Changements · 3</h2><ul class="mq-resultats">{lignes_changements}</ul></section>
</div>'''
        return telephone("Recherche", "Liste-détail · liste",
                         "Éléments d'abord, puis lignes de notes ; le terme cherché est surligné. " + NOTE_DONNEES,
                         contenu, "recherche")

    # --- États -----------------------------------------------------------------------------------

    def etats(self) -> str:
        squelette = '''<div class="mq-pile" aria-busy="true">
  <div class="mq-sq mq-sq--titre"></div><div class="mq-sq mq-sq--ligne"></div><div class="mq-sq mq-sq--role"></div>
  <div class="mq-sq mq-sq--carte"></div><div class="mq-sq mq-sq--carte"></div></div>'''
        vide_filtre = f'''<div class="mq-pile">
  {barre_filtres("Nature", ["Ajout", "Buff", "Nerf", "Refonte", "Retrait"], {"Refonte", "Retrait"}, "<strong>0</strong> changement", effacer=False)}
  <div class="mq-vide"><p class="mq-vide__titre">Aucun changement ne correspond à ces filtres sur la période.</p>
    <button class="pr-btn pr-btn--secondaire" type="button">Tout effacer</button></div></div>'''
        periode_vide = f'''{self._en_tete_recap("3 déc. 2026", "Aucun patch publié depuis.")}
<div class="mq-pile"><div class="mq-vide"><p class="mq-vide__titre">Aucun changement entre le 3 déc. et le 6 déc. 2026.</p>
  <p class="mq-vide__aide">Le prochain patch apparaîtra ici dès sa publication.</p></div></div>'''
        hors_ligne = f'''<p class="mq-bandeau" role="status">{icone("hors-ligne")}Hors ligne : récap enregistré le 3 déc. 2026.</p>
{self._en_tete_recap("15 sept. 2026", "<strong>4</strong> patchs · <strong>42</strong> changements")}
<div class="mq-pile"><section class="mq-categorie">{en_tete_categorie("Tueurs", 4)}{self._carte_trapper()}</section></div>'''
        erreur = '''<div class="mq-pile"><div class="mq-vide"><p class="mq-vide__titre">Le récap n'a pas pu être chargé.</p>
  <p class="mq-vide__aide">L'application ne répond pas. Vérifiez la connexion puis réessayez.</p>
  <button class="pr-btn pr-btn--principal" type="button">Réessayer</button></div></div>'''
        etats = [("Chargement", "Squelette dans la forme du contenu", squelette),
                 ("Vide après filtre", "Dit le filtre, propose de l'effacer", vide_filtre),
                 ("Période sans changement", "Dit ce qui manque, sans inventer", periode_vide),
                 ("Hors ligne", "Le dernier récap reste lisible", hors_ligne),
                 ("Erreur de chargement", "Dit quoi faire, un seul bouton", erreur)]
        return "".join(telephone(titre, "État", note, barre_app("Récap") + contenu, "recap", hauteur=640)
                       for titre, note, contenu in etats)
