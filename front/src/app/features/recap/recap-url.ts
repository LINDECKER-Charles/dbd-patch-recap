import type { Params } from '@angular/router';
import type { Category, Nature } from '../../core/api/contract';
import { CATEGORY_ORDER } from '../../core/api/contract';
import { isCivilDate } from '../../core/format/format';
import { NATURE_MODIFIER } from '../../core/labels/labels';
import {
  ELEMENTS_PARAM,
  IntervalParams,
  PTB_PARAM,
  ROLE_PARAM,
  ROLE_SLUG,
} from '../../core/navigation/app-links';
import type { RoleFilter } from '../../core/preferences/preferences';
import type { RecapView } from '../../shared/ui/en-tete-recap/en-tete-recap';

export type { RecapView };

/**
 * Étape du parcours : le choix des filtres suit le choix d'une période, puis vient la chronologie.
 * Un lien sans étape (partagé, d'une fiche, relance d'office) mène droit aux résultats.
 */
export type RecapStep = 'filters' | 'results';

/**
 * État du récap porté par l'URL (spec front §1.2). `null` : absent de l'URL, la valeur par défaut
 * vient des préférences de l'appareil (rôle, PTB) ou de la règle d'affichage (correctifs).
 */
export interface RecapUrlState {
  readonly from: string | null;
  readonly fromVersion: string | null;
  readonly to: string | null;
  readonly view: RecapView;
  readonly role: RoleFilter | null;
  readonly natures: readonly Nature[];
  readonly categories: readonly Category[];
  /** Clés d'éléments du contrat (`kind:slug`), dans l'ordre du choix ; vide : tous. */
  readonly elements: readonly string[];
  readonly ptb: boolean | null;
  /** Repli « Correctifs » : ouvert, fermé, ou null pour la règle automatique. */
  readonly bugfixes: boolean | null;
  readonly step: RecapStep;
}

export const EMPTY_RECAP_URL_STATE: RecapUrlState = {
  from: null,
  fromVersion: null,
  to: null,
  view: 'chrono',
  role: null,
  natures: [],
  categories: [],
  elements: [],
  ptb: null,
  bugfixes: null,
  step: 'results',
};

/** Noms des paramètres de requête ; ils sont aussi les noms des entrées de la page. */
export const RecapParams = {
  ...IntervalParams,
  view: 'vue',
  role: ROLE_PARAM,
  natures: 'nature',
  categories: 'cat',
  elements: ELEMENTS_PARAM,
  /** Ancien paramètre à une seule clé : lu si `elements` manque, jamais écrit. */
  legacyElement: 'element',
  ptb: PTB_PARAM,
  bugfixes: 'correctifs',
  step: 'etape',
} as const;

const FILTERS_STEP = 'filtres';

export const NATURE_ORDER = Object.keys(NATURE_MODIFIER) as readonly Nature[];

/** Valeurs d'URL en français, comme les noms de paramètres. */
const CATEGORY_SLUG: Readonly<Record<Category, string>> = {
  'new-content': 'nouveau-contenu',
  killers: 'tueurs',
  survivors: 'survivants',
  perks: 'competences',
  addons: 'addons',
  items: 'objets',
  offerings: 'offrandes',
  maps: 'maps',
  systems: 'systemes',
  ui: 'interface',
  events: 'evenements',
  other: 'autres',
};

const VERSION_PATTERN = /^\d[0-9a-z.-]{0,31}$/i;
const ELEMENT_KEY_PATTERN = /^[a-z-]+:[^\s,]{1,120}$/;
/** Borne du nombre de clés lues : une URL forgée ne fait pas filtrer sur des milliers de clés. */
const MAX_ELEMENTS = 50;

export type RawRecapParams = Readonly<Partial<Record<keyof typeof RecapParams, string | null>>>;

/** Lit l'URL ; toute valeur inconnue ou mal formée est ignorée, jamais propagée. */
export function parseRecapUrl(raw: RawRecapParams): RecapUrlState {
  const from = isCivilDate(raw.from) ? raw.from : null;
  const fromVersion =
    from === null && raw.fromVersion && VERSION_PATTERN.test(raw.fromVersion)
      ? raw.fromVersion.toLowerCase()
      : null;
  return {
    from,
    fromVersion,
    to: isCivilDate(raw.to) ? raw.to : null,
    view: raw.view === 'net' ? 'net' : 'chrono',
    role: decode(ROLE_SLUG, raw.role),
    natures: decodeList(NATURE_MODIFIER, NATURE_ORDER, raw.natures),
    categories: decodeList(CATEGORY_SLUG, CATEGORY_ORDER, raw.categories),
    elements: decodeKeys(raw.elements ?? raw.legacyElement),
    ptb: decodeFlag(raw.ptb),
    bugfixes: decodeFlag(raw.bugfixes),
    step: raw.step === FILTERS_STEP ? 'filters' : 'results',
  };
}

/** Paramètres complets de l'URL : une valeur par défaut est retirée (`null`) pour rester lisible. */
export function recapUrlParams(state: RecapUrlState): Params {
  return {
    [RecapParams.from]: state.from,
    [RecapParams.fromVersion]: state.from === null ? state.fromVersion : null,
    [RecapParams.to]: state.to,
    [RecapParams.view]: state.view === 'net' ? 'net' : null,
    [RecapParams.role]: state.role === null ? null : ROLE_SLUG[state.role],
    [RecapParams.natures]: encodeList(NATURE_MODIFIER, state.natures),
    [RecapParams.categories]: encodeList(CATEGORY_SLUG, state.categories),
    [RecapParams.elements]: state.elements.length === 0 ? null : state.elements.join(','),
    [RecapParams.legacyElement]: null,
    [RecapParams.ptb]: encodeFlag(state.ptb),
    [RecapParams.bugfixes]: encodeFlag(state.bugfixes),
    [RecapParams.step]: state.step === 'filters' ? FILTERS_STEP : null,
  };
}

function decode<K extends string>(slugs: Readonly<Record<K, string>>, value: unknown): K | null {
  const entry = Object.entries(slugs).find(([, slug]) => slug === value);
  return entry === undefined ? null : (entry[0] as K);
}

function decodeList<K extends string>(
  slugs: Readonly<Record<K, string>>,
  order: readonly K[],
  value: string | null | undefined,
): readonly K[] {
  if (!value) {
    return [];
  }
  const keys = new Set(value.split(',').map((slug) => decode(slugs, slug.trim())));
  return order.filter((key) => keys.has(key));
}

function encodeList<K extends string>(
  slugs: Readonly<Record<K, string>>,
  keys: readonly K[],
): string | null {
  return keys.length === 0 ? null : keys.map((key) => slugs[key]).join(',');
}

function decodeKeys(value: string | null | undefined): readonly string[] {
  if (!value) {
    return [];
  }
  const keys = value
    .split(',')
    .map((key) => key.trim())
    .filter((key) => ELEMENT_KEY_PATTERN.test(key));
  return [...new Set(keys)].slice(0, MAX_ELEMENTS);
}

function decodeFlag(value: string | null | undefined): boolean | null {
  return value === '1' ? true : value === '0' ? false : null;
}

function encodeFlag(value: boolean | null): string | null {
  return value === null ? null : value ? '1' : '0';
}
