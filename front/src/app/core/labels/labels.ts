import { inject, Injectable } from '@angular/core';
import type { Category, ElementKind, ElementRef, Nature, PatchType } from '../api/contract';
import { I18nService } from '../i18n/i18n';
import type { Language, RoleFilter } from '../preferences/preferences';

// ---------- Correspondance clé du contrat → modificateur de classe de la charte ----------

/** `pr-nature--{…}` */
export const NATURE_MODIFIER: Readonly<Record<Nature, string>> = {
  addition: 'ajout',
  buff: 'buff',
  nerf: 'nerf',
  rework: 'refonte',
  removal: 'retrait',
  fix: 'correctif',
  comfort: 'confort',
  unclassified: 'non-classee',
};

/** `pr-patch--{…}` ; `pr-chrono__item--{…}` pour chapitre et PTB. */
export const PATCH_TYPE_MODIFIER: Readonly<Record<PatchType, string>> = {
  chapter: 'chapitre',
  'mid-chapter': 'mi-chapitre',
  ptb: 'ptb',
  hotfix: 'hotfix',
  bugfix: 'bugfix',
  backend: 'backend',
};

/** Forme de l'emplacement vide (`pr-vide--{…}`), d'après la famille de l'élément. */
export type PlaceholderShape =
  'competence' | 'addon' | 'objet' | 'offrande' | 'pouvoir' | 'personnage' | 'generique';

export const PLACEHOLDER_SHAPE: Readonly<Record<ElementKind, PlaceholderShape>> = {
  perk: 'competence',
  addon: 'addon',
  item: 'objet',
  offering: 'offrande',
  power: 'pouvoir',
  killer: 'personnage',
  survivor: 'personnage',
  map: 'generique',
  realm: 'generique',
  chapter: 'generique',
  mode: 'generique',
  system: 'generique',
};

/** Les familles dont l'image est un portrait (`object-fit: cover`). */
export const PORTRAIT_KINDS: ReadonlySet<ElementKind> = new Set<ElementKind>([
  'killer',
  'survivor',
]);

/** Les familles dont l'image est une vue de royaume, recadrée (`object-fit: cover`). */
export const VIEW_KINDS: ReadonlySet<ElementKind> = new Set<ElementKind>(['map', 'realm']);

/**
 * Les familles dont l'image est prêtée par le propriétaire (règle Icône de docs/api.md : pouvoir
 * du tueur) : elle s'affiche dans la forme de la famille, pour ne pas passer pour le pouvoir.
 */
export const BORROWED_IMAGE_KINDS: ReadonlySet<ElementKind> = new Set<ElementKind>([
  'addon',
  'item',
]);

/** Formes d'un type d'élément (singulier, pluriel) : libellés de type et titres de rangée. */
export const KIND_FORMS: Readonly<
  Record<Language, Readonly<Record<ElementKind, readonly [string, string]>>>
> = {
  fr: {
    killer: ['Tueur', 'Tueurs'],
    power: ['Pouvoir', 'Pouvoirs'],
    survivor: ['Survivant', 'Survivants'],
    perk: ['Compétence', 'Compétences'],
    addon: ['Add-on', 'Add-ons'],
    item: ['Objet', 'Objets'],
    offering: ['Offrande', 'Offrandes'],
    map: ['Map', 'Maps'],
    realm: ['Royaume', 'Royaumes'],
    chapter: ['Chapitre', 'Chapitres'],
    mode: ['Mode', 'Modes'],
    system: ['Système', 'Systèmes'],
  },
  en: {
    killer: ['Killer', 'Killers'],
    power: ['Power', 'Powers'],
    survivor: ['Survivor', 'Survivors'],
    perk: ['Perk', 'Perks'],
    addon: ['Add-on', 'Add-ons'],
    item: ['Item', 'Items'],
    offering: ['Offering', 'Offerings'],
    map: ['Map', 'Maps'],
    realm: ['Realm', 'Realms'],
    chapter: ['Chapter', 'Chapters'],
    mode: ['Mode', 'Modes'],
    system: ['System', 'Systems'],
  },
};

// ---------- Lexique de la charte ----------

interface Lexicon {
  readonly nature: Readonly<Record<Nature, string>>;
  readonly patchType: Readonly<Record<PatchType, string>>;
  readonly category: Readonly<Record<Category, string>>;
  readonly role: Readonly<Record<RoleFilter, string>>;
  readonly defaultPatchName: Readonly<Record<Exclude<PatchType, 'chapter'>, string>>;
  readonly chapterName: (number: string | null) => string;
}

const LEXICON: Readonly<Record<Language, Lexicon>> = {
  fr: {
    nature: {
      addition: 'Ajout',
      buff: 'Buff',
      nerf: 'Nerf',
      rework: 'Refonte',
      removal: 'Retrait',
      fix: 'Correctif',
      comfort: 'Confort',
      unclassified: 'Non classée',
    },
    patchType: {
      chapter: 'Chapitre',
      'mid-chapter': 'Mi-chapitre',
      ptb: 'PTB',
      hotfix: 'Hotfix',
      bugfix: 'Bugfix',
      backend: 'Backend',
    },
    category: {
      'new-content': 'Nouveau contenu',
      killers: 'Tueurs',
      survivors: 'Survivants',
      perks: 'Compétences',
      addons: 'Add-ons',
      items: 'Objets',
      offerings: 'Offrandes',
      maps: 'Maps',
      systems: 'Systèmes et règles',
      ui: 'Interface et confort',
      events: 'Événements et modes',
      other: 'Autres changements',
    },
    role: { killer: 'Tueurs', survivor: 'Survivants', both: 'Les deux' },
    defaultPatchName: {
      'mid-chapter': 'Mi-chapitre',
      ptb: 'Test public',
      hotfix: 'Correctifs',
      bugfix: 'Correctifs',
      backend: 'Mise à jour backend',
    },
    chapterName: (number) => (number === null ? 'Chapitre' : `Chapitre ${number}`),
  },
  en: {
    nature: {
      addition: 'Addition',
      buff: 'Buff',
      nerf: 'Nerf',
      rework: 'Rework',
      removal: 'Removal',
      fix: 'Fix',
      comfort: 'Quality of life',
      unclassified: 'Unclassified',
    },
    patchType: {
      chapter: 'Chapter',
      'mid-chapter': 'Mid-chapter',
      ptb: 'PTB',
      hotfix: 'Hotfix',
      bugfix: 'Bugfix',
      backend: 'Backend',
    },
    category: {
      'new-content': 'New content',
      killers: 'Killers',
      survivors: 'Survivors',
      perks: 'Perks',
      addons: 'Add-ons',
      items: 'Items',
      offerings: 'Offerings',
      maps: 'Maps',
      systems: 'Systems and rules',
      ui: 'Interface and comfort',
      events: 'Events and modes',
      other: 'Other changes',
    },
    role: { killer: 'Killers', survivor: 'Survivors', both: 'Both' },
    defaultPatchName: {
      'mid-chapter': 'Mid-chapter',
      ptb: 'Public test',
      hotfix: 'Fixes',
      bugfix: 'Fixes',
      backend: 'Backend update',
    },
    chapterName: (number) => (number === null ? 'Chapter' : `Chapter ${number}`),
  },
};

/** Libellés des énumérations du contrat dans la langue courante (lexique de la charte). */
@Injectable({ providedIn: 'root' })
export class Labels {
  private readonly language = inject(I18nService).language;

  nature(nature: Nature): string {
    return this.lexicon().nature[nature];
  }

  patchType(type: PatchType): string {
    return this.lexicon().patchType[type];
  }

  kind(kind: ElementKind): string {
    return KIND_FORMS[this.language()][kind][0];
  }

  /** Pluriel du type (« Tueurs », « Add-ons ») : titre d'une rangée d'éléments. */
  kindPlural(kind: ElementKind): string {
    return KIND_FORMS[this.language()][kind][1];
  }

  category(category: Category): string {
    return this.lexicon().category[category];
  }

  role(role: RoleFilter): string {
    return this.lexicon().role[role];
  }

  /**
   * Nom français officiel, affiché en complément du nom anglais (ADR 0010) : en interface
   * française seulement, et s'il diffère du nom anglais. Sinon null.
   */
  frenchName(element: Pick<ElementRef, 'name' | 'nameFr'> | null): string | null {
    return this.language() === 'fr' && element?.nameFr && element.nameFr !== element.name
      ? element.nameFr
      : null;
  }

  /**
   * Nom affiché d'un patch : son nom publié (donnée, en anglais) ou, à défaut, un libellé
   * d'interface. `isContent` dit s'il faut baliser `lang="en"`.
   */
  patchName(patch: { type: PatchType; name: string | null; chapterNumber?: string | null }): {
    text: string;
    isContent: boolean;
  } {
    if (patch.name !== null && patch.name.trim() !== '') {
      return { text: patch.name, isContent: true };
    }
    const lexicon = this.lexicon();
    return {
      text:
        patch.type === 'chapter'
          ? lexicon.chapterName(patch.chapterNumber ?? null)
          : lexicon.defaultPatchName[patch.type],
      isContent: false,
    };
  }

  private lexicon(): Lexicon {
    return LEXICON[this.language()];
  }
}
