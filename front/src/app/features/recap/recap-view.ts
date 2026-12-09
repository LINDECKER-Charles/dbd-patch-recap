import {
  type BugfixGroup,
  type BugfixSummary,
  type ChangeBlock,
  type Category,
  CATEGORY_ORDER,
  type ElementRef,
  type Nature,
  type PatchRef,
  type PatchType,
  type Recap,
  type RecapItem,
  type RecapStep,
  type Role,
} from '../../core/api/contract';
import type { RoleFilter } from '../../core/preferences/preferences';
import { NATURE_ORDER } from './recap-url';

/**
 * Dérivations du récap côté client (docs/api.md : « le front dérive de `items` la vue état net,
 * la vue chronologique, les filtres et leurs comptes »). Fonctions pures, sans Angular.
 *
 * Unité de compte : le bloc (ADR 0003), comme `totals.changes`. Le rôle et l'élément se jugent sur
 * l'élément (sans élément, sur les mentions du bloc), la catégorie sur `item.categories` (la sienne
 * et celles de ses blocs), la nature bloc par bloc.
 *
 * Correctifs : le récap n'en donne que des résumés par patch (`BugfixSummary`), les blocs se
 * chargent à l'ouverture d'un patch. Chaque bloc se juge sur son thème et ses clés
 * (`BugfixSummary.categories` et `keys`, refaits par `bugfixTopic` et `bugfixKeys` sur un bloc
 * chargé) : résumé replié et blocs chargés donnent le même compte, quels que soient les filtres.
 */

export interface RecapFilters {
  readonly role: RoleFilter;
  readonly natures: readonly Nature[];
  readonly categories: readonly Category[];
  /** Clés d'éléments (union) : chacune retient l'élément et ceux dont il est le propriétaire. */
  readonly elements: readonly string[];
}

export const NO_FILTERS: RecapFilters = {
  role: 'both',
  natures: [],
  categories: [],
  elements: [],
};

/** Une carte affichée : bloc d'affichage (éventuellement fusionné) et ce que la carte en dit. */
export interface RecapCard {
  readonly key: string;
  readonly block: ChangeBlock;
  /** `undefined` : l'élément le plus précis du chemin du bloc (correctifs). */
  readonly element: ElementRef | null | undefined;
  readonly natures: readonly Nature[];
  readonly patchType: PatchType;
  /** Étapes de l'élément sur la période : « Modifiée N fois » à partir de 2. */
  readonly stepCount: number;
}

export interface CategoryGroup {
  readonly category: Category;
  /** Blocs de changement de la catégorie, même unité que l'en-tête du récap et que la barre. */
  readonly changeCount: number;
  readonly cards: readonly RecapCard[];
}

export interface PatchGroup {
  readonly patch: PatchRef;
  readonly cards: readonly RecapCard[];
}

interface FilteredStep {
  readonly step: RecapStep;
  readonly blocks: readonly ChangeBlock[];
}

export interface FilteredItem {
  readonly item: RecapItem;
  /** Étapes qui gardent au moins un bloc après le filtre de nature. */
  readonly steps: readonly FilteredStep[];
}

/** Correctifs d'un patch retenus par les filtres, avant chargement des blocs. */
export interface FilteredBugfixSummary {
  readonly patch: PatchRef;
  readonly count: number;
}

export interface FilteredRecap {
  readonly items: readonly FilteredItem[];
  readonly bugfixes: readonly FilteredBugfixSummary[];
  readonly changeCount: number;
  readonly bugfixCount: number;
}

/** Nature de tout bloc `bugfix` (l'ingestion n'en attribue pas d'autre). */
const BUGFIX_NATURE: Nature = 'fix';

// ---------- Filtres ----------

/** Rôle de chaque clé de facette (règle « Filtres du front ») ; une clé hors facettes est neutre. */
export type KeyRoles = ReadonlyMap<string, Role | null>;

export function keyRoles(recap: Pick<Recap, 'facets'>): KeyRoles {
  return new Map(recap.facets.map((facet) => [facet.element.key, facet.element.role]));
}

export function roleMatches(filter: RoleFilter, role: Role | null): boolean {
  return filter === 'both' || role === null || role === filter;
}

function anyOf<T>(selected: readonly T[], values: readonly T[]): boolean {
  return selected.length === 0 || values.some((value) => selected.includes(value));
}

/** Chaque élément suivi de son propriétaire, sans doublon, dans l'ordre de première apparition. */
export function elementKeys(elements: readonly ElementRef[]): string[] {
  return [
    ...new Set(
      elements.flatMap((element) =>
        element.owner === null ? [element.key] : [element.key, element.owner.key],
      ),
    ),
  ];
}

/** Règle « Clés d'un correctif » : chemin puis mentions ; égale à `BugfixSummary.keys[i]`. */
export function bugfixKeys(block: ChangeBlock): string[] {
  return elementKeys([...block.elementPath, ...block.mentions]);
}

/** Clés d'un item : son élément, ou, sans élément, les mentions de son bloc. */
function itemKeys(item: RecapItem): string[] {
  return item.element === null
    ? elementKeys(item.steps.flatMap((step) => step.blocks.flatMap((block) => block.mentions)))
    : elementKeys([item.element]);
}

/** Un correctif garde le rôle `R` si aucune de ses clés n'a de rôle, ou si l'une a le rôle `R`. */
function bugfixRoleMatches(filter: RoleFilter, keys: readonly string[], roles: KeyRoles): boolean {
  if (filter === 'both') {
    return true;
  }
  const assigned = keys.map((key) => roles.get(key) ?? null).filter((role) => role !== null);
  return assigned.length === 0 || assigned.includes(filter);
}

/** Ce que les filtres jugent d'un correctif, identique replié (résumé) et chargé (bloc). */
interface BugfixTraits {
  readonly topic: Category;
  readonly keys: readonly string[];
}

/** Catégorie, élément et rôle d'un correctif : une seule règle pour le résumé et le bloc chargé. */
function keepsBugfix(
  { topic, keys }: BugfixTraits,
  filters: RecapFilters,
  roles: KeyRoles,
): boolean {
  return (
    anyOf(filters.categories, [topic]) &&
    anyOf(filters.elements, keys) &&
    bugfixRoleMatches(filters.role, keys, roles)
  );
}

/** Correctifs repliés d'un patch retenus par les filtres, bloc par bloc (`categories[i]`, `keys[i]`). */
function keptBugfixCount(summary: BugfixSummary, filters: RecapFilters, roles: KeyRoles): number {
  return summary.keys.filter((keys, index) =>
    keepsBugfix({ topic: summary.categories[index], keys }, filters, roles),
  ).length;
}

export function filterRecap(
  recap: Recap,
  filters: RecapFilters,
  roles: KeyRoles = keyRoles(recap),
): FilteredRecap {
  const items: FilteredItem[] = [];
  let changeCount = 0;
  for (const item of recap.items) {
    if (
      !roleMatches(filters.role, item.role) ||
      !anyOf(filters.categories, item.categories) ||
      !anyOf(filters.elements, itemKeys(item))
    ) {
      continue;
    }
    const steps = item.steps
      .map((step) => ({
        step,
        blocks: step.blocks.filter((block) => anyOf(filters.natures, block.natures)),
      }))
      .filter((step) => step.blocks.length > 0);
    if (steps.length > 0) {
      items.push({ item, steps });
      changeCount += steps.reduce((sum, step) => sum + step.blocks.length, 0);
    }
  }

  const bugfixes: FilteredBugfixSummary[] = [];
  let bugfixCount = 0;
  if (anyOf(filters.natures, [BUGFIX_NATURE])) {
    for (const summary of recap.bugfixes) {
      const count = keptBugfixCount(summary, filters, roles);
      if (count > 0) {
        bugfixes.push({ patch: summary.patch, count });
        bugfixCount += count;
      }
    }
  }
  return { items, bugfixes, changeCount, bugfixCount };
}

/** Thème d'un correctif (« Bug Fixes › Perks » → perks), à défaut sa catégorie : `categories[i]`. */
export function bugfixTopic(block: ChangeBlock): Category {
  return block.topic ?? block.category;
}

/** Correctifs chargés d'un patch retenus par tous les filtres, rôle et élément compris. */
export function filterBugfixBlocks(
  blocks: readonly ChangeBlock[],
  filters: RecapFilters,
  roles: KeyRoles,
): ChangeBlock[] {
  return blocks.filter(
    (block) =>
      anyOf(filters.natures, block.natures) &&
      keepsBugfix({ topic: bugfixTopic(block), keys: bugfixKeys(block) }, filters, roles),
  );
}

export function isFiltered(filters: RecapFilters): boolean {
  return (
    filters.role !== 'both' ||
    filters.natures.length > 0 ||
    filters.categories.length > 0 ||
    filters.elements.length > 0
  );
}

/**
 * Repli « Correctifs » : choix explicite de l'utilisateur, sinon déplié quand la puce Correctif
 * est active ou quand il ne reste que des correctifs.
 */
export function bugfixesExpanded(
  explicit: boolean | null,
  filters: RecapFilters,
  filtered: Pick<FilteredRecap, 'changeCount' | 'bugfixCount'>,
): boolean {
  if (explicit !== null) {
    return explicit;
  }
  return (
    filters.natures.includes('fix') || (filtered.changeCount === 0 && filtered.bugfixCount > 0)
  );
}

// ---------- Fusion des blocs d'une étape ----------

/**
 * Une étape peut compter plusieurs blocs pour un même élément (une entrée de liste par bloc,
 * ADR 0003) alors qu'une carte n'en montre qu'un. Les blocs d'une même section d'une même note
 * sont fusionnés dans l'ordre de la note ; une autre section donne une autre carte, pour que
 * chaque carte garde sa référence exacte (F9). Aucune ligne n'est perdue ni réécrite.
 */
export function mergeBlocks(blocks: readonly ChangeBlock[]): ChangeBlock[] {
  const groups = new Map<string, ChangeBlock[]>();
  for (const block of blocks) {
    const id = `${block.source.noteId}\u0000${block.source.sectionPath.join('\u0000')}`;
    const group = groups.get(id);
    if (group === undefined) {
      groups.set(id, [block]);
    } else {
      group.push(block);
    }
  }
  return [...groups.values()].map((group) =>
    group.length === 1
      ? group[0]
      : {
          ...group[0],
          natures: union(group.map((block) => block.natures)),
          deferred: group.some((block) => block.deferred),
          mentions: uniqueByKey(group.flatMap((block) => block.mentions)),
          lines: group.flatMap((block) => block.lines),
        },
  );
}

function union<T>(lists: readonly (readonly T[])[]): T[] {
  return [...new Set(lists.flat())];
}

function uniqueByKey(elements: readonly ElementRef[]): ElementRef[] {
  return [...new Map(elements.map((element) => [element.key, element])).values()];
}

// ---------- Vue état net ----------

/**
 * Une carte par élément retenu, groupée par catégorie dans l'ordre fixe. La carte montre l'état
 * de la dernière étape de la période (tous ses blocs) et les natures de toutes les étapes ; le
 * filtre de nature ne décide que de la présence de l'élément.
 */
export function netGroups(filtered: FilteredRecap): CategoryGroup[] {
  const byCategory = new Map<Category, FilteredItem[]>();
  for (const entry of filtered.items) {
    const list = byCategory.get(entry.item.category) ?? [];
    list.push(entry);
    byCategory.set(entry.item.category, list);
  }
  return CATEGORY_ORDER.filter((category) => byCategory.has(category)).map((category) => {
    const entries = byCategory.get(category) ?? [];
    return {
      category,
      changeCount: entries.reduce(
        (sum, { steps }) => sum + steps.reduce((total, step) => total + step.blocks.length, 0),
        0,
      ),
      cards: entries.flatMap(({ item }) => netCards(item)),
    };
  });
}

/**
 * Éléments apparus sur la période, en tête du nouveau contenu (vue état net). Un nouvel élément
 * est un ajout de la catégorie « Nouveau contenu » : il suit les filtres de rôle, d'élément, de
 * catégorie (`new-content`) et de nature (`addition`).
 */
export function visibleNewElements(recap: Recap, filters: RecapFilters): ElementRef[] {
  if (!anyOf(filters.categories, ['new-content']) || !anyOf(filters.natures, ['addition'])) {
    return [];
  }
  return recap.newElements.filter(
    (element) =>
      roleMatches(filters.role, element.role) && anyOf(filters.elements, elementKeys([element])),
  );
}

function netCards(item: RecapItem): RecapCard[] {
  const last = item.steps.at(-1);
  if (last === undefined) {
    return [];
  }
  return mergeBlocks(last.blocks).map((block, index) => ({
    key: `${item.key}#${index}`,
    block,
    element: item.element,
    natures: item.natures,
    patchType: last.patch.type,
    stepCount: item.steps.length,
  }));
}

// ---------- Vue chronologique ----------

/** Les mêmes blocs, groupés par patch dans l'ordre de sortie (F3), sans « Modifiée N fois ». */
export function chronoGroups(filtered: FilteredRecap, patches: readonly PatchRef[]): PatchGroup[] {
  const groups = new Map<string, { patch: PatchRef; cards: RecapCard[] }>();
  for (const { item, steps } of filtered.items) {
    for (const { step, blocks } of steps) {
      const group = groups.get(step.patch.id) ?? { patch: step.patch, cards: [] };
      mergeBlocks(blocks).forEach((block, index) =>
        group.cards.push({
          key: `${item.key}@${step.patch.id}#${index}`,
          block,
          element: item.element,
          natures: block.natures,
          patchType: step.patch.type,
          stepCount: 1,
        }),
      );
      groups.set(step.patch.id, group);
    }
  }
  return sortByRelease([...groups.values()], patches);
}

function sortByRelease<T extends { patch: PatchRef }>(
  groups: T[],
  patches: readonly PatchRef[],
): T[] {
  const rank = new Map(patches.map((patch, index) => [patch.id, index]));
  return groups.sort(
    (a, b) =>
      (rank.get(a.patch.id) ?? Number.MAX_SAFE_INTEGER) -
        (rank.get(b.patch.id) ?? Number.MAX_SAFE_INTEGER) ||
      a.patch.date.localeCompare(b.patch.date) ||
      a.patch.id.localeCompare(b.patch.id),
  );
}

// ---------- Correctifs ----------

export interface BugfixSection {
  readonly topic: Category;
  readonly cards: readonly RecapCard[];
}

/** Groupes de correctifs repliés, un par patch, dans l'ordre de sortie. */
export function bugfixGroups(
  filtered: FilteredRecap,
  patches: readonly PatchRef[],
): FilteredBugfixSummary[] {
  return sortByRelease([...filtered.bugfixes], patches);
}

/** Correctifs chargés d'un patch, filtrés, par thème dans l'ordre fixe des catégories. */
export function bugfixSections(
  group: BugfixGroup,
  filters: RecapFilters,
  roles: KeyRoles,
): BugfixSection[] {
  const byTopic = new Map<Category, RecapCard[]>();
  for (const block of filterBugfixBlocks(group.blocks, filters, roles)) {
    const cards = byTopic.get(bugfixTopic(block)) ?? [];
    cards.push({
      key: block.id,
      block,
      element: undefined,
      natures: block.natures,
      patchType: group.patch.type,
      stepCount: 1,
    });
    byTopic.set(bugfixTopic(block), cards);
  }
  return CATEGORY_ORDER.filter((topic) => byTopic.has(topic)).map((topic) => ({
    topic,
    cards: byTopic.get(topic) ?? [],
  }));
}

// ---------- Options des filtres ----------

/**
 * Catégories proposées : celles que testent les filtres (`item.categories`, thèmes des
 * correctifs), plus celles déjà choisies (une puce active reste retirable), ordre fixe. Aucune
 * puce ne peut ainsi ne rien retenir sans avoir été choisie.
 */
export function presentCategories(recap: Recap, selected: readonly Category[] = []): Category[] {
  const present = new Set<Category>([
    ...selected,
    ...recap.items.flatMap((item) => item.categories),
  ]);
  for (const summary of recap.bugfixes) {
    for (const topic of summary.topics) {
      present.add(topic.key);
    }
  }
  return CATEGORY_ORDER.filter((category) => present.has(category));
}

/**
 * Natures proposées, même règle : celles des blocs de changement, `fix` s'il y a des correctifs,
 * plus celles déjà choisies ; ordre fixe. Buff et Nerf ne sortent qu'une fois classés (ADR 0004).
 */
export function presentNatures(recap: Recap, selected: readonly Nature[] = []): Nature[] {
  const present = new Set<Nature>([
    ...selected,
    ...recap.items.flatMap((item) =>
      item.steps.flatMap((step) => step.blocks.flatMap((block) => block.natures)),
    ),
  ]);
  if (recap.bugfixes.some((summary) => summary.count > 0)) {
    present.add(BUGFIX_NATURE);
  }
  return NATURE_ORDER.filter((nature) => present.has(nature));
}

/** Le récap ne contient aucun bloc : « Aucun changement entre le … et le … ». */
export function isEmptyRecap(recap: Recap): boolean {
  return (
    recap.items.every((item) => item.steps.every((step) => step.blocks.length === 0)) &&
    recap.bugfixes.every((summary) => summary.count === 0) &&
    recap.newElements.length === 0
  );
}

/** Ordre des versions live (`10.2.2b` après `10.2.2`) : segments numériques, puis suffixe. */
export function compareVersions(a: string, b: string): number {
  const parse = (version: string) =>
    version.split('.').map((segment) => {
      const match = /^(\d+)(.*)$/.exec(segment);
      return match === null
        ? { number: -1, suffix: segment }
        : { number: Number(match[1]), suffix: match[2] };
    });
  const left = parse(a);
  const right = parse(b);
  for (let index = 0; index < Math.max(left.length, right.length); index++) {
    const x = left[index] ?? { number: 0, suffix: '' };
    const y = right[index] ?? { number: 0, suffix: '' };
    const order = x.number - y.number || x.suffix.localeCompare(y.suffix);
    if (order !== 0) {
      return order;
    }
  }
  return 0;
}

/**
 * Trous de couverture de la période : versions live connues absentes, strictement comprises entre
 * le premier et le dernier patch live du récap. `coverage.gaps` n'est pas borné par l'API.
 */
export function gapsWithin(recap: Recap): string[] {
  const live = recap.patches.filter((patch) => patch.channel === 'live');
  const first = live.at(0)?.version;
  const last = live.at(-1)?.version;
  if (first === undefined || last === undefined) {
    return [];
  }
  return recap.coverage.gaps.filter(
    (gap) => compareVersions(gap, first) > 0 && compareVersions(gap, last) < 0,
  );
}
