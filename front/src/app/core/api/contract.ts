/**
 * Contrat de l'API, miroir exact de docs/api.md. Un champ ajouté ici s'ajoute aussi côté back,
 * dans le même changement. Les libellés d'interface ne viennent jamais de l'API : voir
 * core/labels pour la traduction des clés d'énumération.
 */

// ---------- Énumérations ----------

export type Role = 'killer' | 'survivor';
export type Channel = 'live' | 'ptb';
export type PatchType = 'chapter' | 'mid-chapter' | 'ptb' | 'hotfix' | 'bugfix' | 'backend';
export type Nature =
  'addition' | 'buff' | 'nerf' | 'rework' | 'removal' | 'fix' | 'comfort' | 'unclassified';
export type ElementKind =
  | 'killer'
  | 'power'
  | 'survivor'
  | 'perk'
  | 'addon'
  | 'item'
  | 'offering'
  | 'map'
  | 'realm'
  | 'chapter'
  | 'mode'
  | 'system';
export type Category =
  | 'new-content'
  | 'killers'
  | 'survivors'
  | 'perks'
  | 'addons'
  | 'items'
  | 'offerings'
  | 'maps'
  | 'systems'
  | 'ui'
  | 'events'
  | 'other';
export type BlockRole = 'change' | 'bugfix' | 'ptb-delta' | 'ptb-fix' | 'known-issue' | 'meta';
export type LineStatus = 'delta' | 'context' | 'unknown';
export type NoteKind = 'main' | 'hotfix' | 'ptb-to-live' | 'release-info';
/** Raison d'un texte d'état absent (docs/api.md, « Raisons d'absence »). */
export type StateGap = 'undocumented' | 'outdated';
export type BeforeGap = 'introduced' | StateGap;

/** Ordre d'affichage fixe des catégories. */
export const CATEGORY_ORDER: readonly Category[] = [
  'new-content',
  'killers',
  'survivors',
  'perks',
  'addons',
  'items',
  'offerings',
  'maps',
  'systems',
  'ui',
  'events',
  'other',
];

/**
 * Types des éléments filtrables du récap (`Recap.facets`, règle « Facettes »), dans l'ordre de
 * l'API : c'est aussi l'ordre des rangées de la galerie de filtres.
 */
export const FACET_KINDS: readonly ElementKind[] = [
  'killer',
  'survivor',
  'power',
  'perk',
  'addon',
  'item',
  'offering',
  'map',
];

/** Codes stables de l'extension `code` des ProblemDetails. */
export type ApiProblemCode =
  | 'invalid-interval'
  | 'unknown-version'
  | 'not-found'
  | 'invalid-query'
  | 'rate-limited'
  | 'method-not-allowed'
  | 'internal-error';

// ---------- Types partagés ----------

export interface ImageRef {
  url: string;
  width: number | null;
  height: number | null;
  /**
   * Règle Icône : image à poser dans la forme de la famille (glyphe du jeu sans cadre, ou image
   * prêtée par le propriétaire). Toujours faux hors `ElementRef.icon`.
   */
  framed: boolean;
}

export interface ElementOwnerRef {
  key: string;
  kind: ElementKind;
  slug: string;
  name: string;
}

export interface ElementRef {
  /** `${kind}:${slug}`, stable, indépendant du nom. */
  key: string;
  kind: ElementKind;
  slug: string;
  /** Anglais, casse d'origine. */
  name: string;
  nameFr: string | null;
  /** null : élément neutre (map, système…). */
  role: Role | null;
  owner: ElementOwnerRef | null;
  icon: ImageRef | null;
}

export interface PatchRef {
  /** "10.3.0" pour le live, "10.3.0-ptb" pour la PTB. */
  id: string;
  version: string;
  channel: Channel;
  type: PatchType;
  name: string | null;
  /** Date civile `YYYY-MM-DD` de la note principale. */
  date: string;
}

export interface SourceRef {
  patchId: string;
  version: string;
  noteId: string;
  sectionPath: string[];
  url: string | null;
  source: 'steam';
  publishedAt: string;
  archivedAt: string;
  /** Vrai si la note a une URL (disponibilité non vérifiée) ; faux : « Copie archivée le … ». */
  online: boolean;
}

export interface ChangeLine {
  text: string;
  depth: number;
  status: LineStatus;
  previousValue: string | null;
  devNote: boolean;
  heading: boolean;
}

export interface ChangeBlock {
  id: string;
  role: BlockRole;
  category: Category;
  topic: Category | null;
  natures: Nature[];
  elementPath: ElementRef[];
  mentions: ElementRef[];
  deferred: boolean;
  lines: ChangeLine[];
  source: SourceRef;
}

export interface Coverage {
  floorVersion: string;
  floorDate: string;
  gaps: string[];
}

export interface Interval {
  from: string;
  to: string;
  fromVersion: string | null;
  toVersion: string | null;
  toIsLatest: boolean;
}

// ---------- GET /api/meta ----------

export interface Meta {
  apiVersion: string;
  latestLive: PatchRef | null;
  coverage: Coverage;
  lastIngestion: { at: string; status: 'ok' | 'failed' } | null;
  mediaEnabled: boolean;
}

// ---------- GET /api/patches ----------

export interface CategoryCount {
  key: Category;
  count: number;
}

export interface PatchSummary extends PatchRef {
  complete: boolean;
  changeCount: number;
  bugfixCount: number;
  categories: CategoryCount[];
  newContent: { kind: ElementKind; count: number }[];
  chapterNumber: string | null;
  keyart: ImageRef | null;
  relatedPtbId: string | null;
  relatedLiveId: string | null;
}

export interface PatchList {
  patches: PatchSummary[];
}

// ---------- GET /api/patches/{id} ----------

export interface SourceNoteRef {
  id: string;
  kind: NoteKind;
  title: string;
  url: string | null;
  source: 'steam';
  publishedAt: string;
  archivedAt: string;
  online: boolean;
}

export interface PatchSection {
  path: string[];
  role: BlockRole;
  category: Category;
  blocks: ChangeBlock[];
}

export interface PatchDetail {
  patch: PatchSummary;
  notes: SourceNoteRef[];
  previous: PatchRef | null;
  next: PatchRef | null;
  sections: PatchSection[];
}

// ---------- GET /api/patches/{id}/bugfixes ----------

export interface BugfixGroup {
  patch: PatchRef;
  /** Nombre décroissant. */
  topics: CategoryCount[];
  /** Blocs de rôle 'bugfix', ordre de la note ; [] pour un patch sans correctif. */
  blocks: ChangeBlock[];
}

// ---------- GET /api/recap ----------

export interface RecapStep {
  patch: PatchRef;
  natures: Nature[];
  blocks: ChangeBlock[];
}

export interface RecapItem {
  /** Clé de l'élément, ou `block:${blockId}` pour un bloc sans élément. */
  key: string;
  element: ElementRef | null;
  /**
   * Catégorie d'affichage : 'new-content' si nouveau, sinon d'après le type d'élément (un objet
   * dont le propriétaire est un tueur va dans 'killers').
   */
  category: Category;
  /**
   * Sa catégorie et celles de ses blocs, ordre fixe ; 'new-content' seulement si isNew. C'est elle
   * que testent les filtres.
   */
  categories: Category[];
  role: Role | null;
  natures: Nature[];
  /** category === 'new-content'. */
  isNew: boolean;
  steps: RecapStep[];
}

/** Correctifs d'un patch du récap, sans blocs (GET /api/patches/{id}/bugfixes). */
export interface BugfixSummary {
  patch: PatchRef;
  /** Blocs de rôle 'bugfix' du patch. */
  count: number;
  /** Nombre décroissant. */
  topics: CategoryCount[];
  /**
   * Un tableau par bloc, ordre de la note (`keys.length === count`) : clés de son chemin puis de ses
   * mentions, chacune suivie de celle de son propriétaire, sans doublon (règle « Clés d'un
   * correctif ») ; [] pour un bloc sans élément.
   */
  keys: string[][];
  /**
   * Thème de chaque bloc (`topic`, à défaut `category`), même ordre que `keys`
   * (`categories.length === keys.length === count`) ; `topics` en est le décompte.
   */
  categories: Category[];
}

/** Élément filtrable du récap (règle « Facettes » de docs/api.md). */
export interface RecapFacet {
  /**
   * Complet, icône comprise. Les propriétaires y figurent : un personnage, ou un objet de survivant
   * (`item:fog-vial`) pour ses add-ons ; `owner.kind` peut donc valoir `item`, et `role` retombe
   * sur celui du propriétaire.
   */
  element: ElementRef;
  /**
   * Blocs 'change' que garde le filtre sur cette clé : ceux qui le ciblent, lui ou un élément qui lui
   * appartient ; sans élément, ceux qui le mentionnent, lui ou un de ses éléments.
   */
  changes: number;
  /** Blocs 'bugfix' de l'intervalle dont les `keys` contiennent cette clé. */
  bugfixes: number;
}

export interface RecapTotals {
  patches: number;
  changes: number;
  elements: number;
  perks: number;
  bugfixes: number;
}

export interface Recap {
  interval: Interval;
  coverage: Coverage & { startsBeforeFloor: boolean };
  totals: RecapTotals;
  patches: PatchSummary[];
  /** Éléments apparus dans l'intervalle, personnages compris, ordre d'apparition. */
  newElements: ElementRef[];
  /** Éléments filtrables : type (ordre de FACET_KINDS), puis nom sans « The », casse et accents ignorés. */
  facets: RecapFacet[];
  items: RecapItem[];
  bugfixes: BugfixSummary[];
  generatedAt: string;
}

// ---------- GET /api/elements ----------

export interface ElementList {
  elements: ElementRef[];
}

export interface ElementState {
  patch: PatchRef;
  lines: string[];
}

export interface HistoryEntry {
  patch: PatchRef;
  natures: Nature[];
  blocks: ChangeBlock[];
  mentions: ChangeBlock[];
}

export interface ElementDetail {
  element: ElementRef;
  owner: ElementRef | null;
  children: { kind: ElementKind; elements: ElementRef[] }[];
  aliases: { name: string; until: PatchRef | null }[];
  firstSeen: PatchRef | null;
  releaseDate: string | null;
  officialSummary: { en: string | null; fr: string | null };
  /** Dernier texte complet live, s'il n'est pas périmé. */
  currentState: ElementState | null;
  /** Raison d'un currentState nul ; null s'il est présent. */
  currentStateGap: StateGap | null;
  documentedSince: string;
  media: {
    portrait: ImageRef | null;
    render: ImageRef | null;
    background: ImageRef | null;
    views: ImageRef[];
  };
  history: HistoryEntry[];
}

// ---------- GET /api/elements/{kind}/{slug}/net ----------

export interface DiffSegment {
  text: string;
  op: 'equal' | 'delete' | 'insert';
}

export interface NetSide {
  patch: PatchRef;
  segments: DiffSegment[];
}

export interface NetState {
  element: ElementRef;
  interval: Interval;
  /** Textes live seulement, même avec includePtb. */
  before: NetSide | null;
  after: NetSide | null;
  beforeGap: BeforeGap | null;
  afterGap: StateGap | null;
  /** L'élément est apparu dans l'intervalle : rien n'existait avant. */
  introducedIn: PatchRef | null;
  documentedSince: string;
  steps: RecapStep[];
}

// ---------- GET /api/search ----------

export interface SearchElementHit {
  element: ElementRef;
  match: 'name' | 'alias' | 'french-name' | 'owner';
  /** Ancien nom, ou nom français, qui a trouvé l'élément. */
  matchedAlias: string | null;
  changeCount: number;
}

export interface SearchChangeHit {
  block: ChangeBlock;
  element: ElementRef | null;
  snippet: string;
  /** [début, longueur] dans snippet. */
  highlights: [number, number][];
}

export interface SearchResult {
  query: string;
  elements: SearchElementHit[];
  changes: SearchChangeHit[];
  patches: PatchRef[];
}
