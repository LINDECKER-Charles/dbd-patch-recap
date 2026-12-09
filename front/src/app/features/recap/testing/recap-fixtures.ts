import {
  type BugfixGroup,
  type BugfixSummary,
  CATEGORY_ORDER,
  type ChangeBlock,
  type ElementRef,
  type PatchRef,
  type Recap,
  type RecapFacet,
  type RecapItem,
  type RecapStep,
} from '../../../core/api/contract';
import {
  changeBlock,
  changeLine,
  elementRef,
  interval,
  patchRef,
  patchSummary,
  sourceRef,
} from '../../../../testing/fixtures';

/** Patchs de la période type : 10.2.0 (mi-chapitre) puis 10.3.0 (chapitre) puis 10.3.1 (bugfix). */
export const P1020 = patchRef({
  id: '10.2.0',
  version: '10.2.0',
  type: 'mid-chapter',
  name: null,
  date: '2026-10-01',
});
export const P1030 = patchRef();
export const P1031 = patchRef({
  id: '10.3.1',
  version: '10.3.1',
  type: 'bugfix',
  name: null,
  date: '2026-12-01',
});

export const SPRINT_BURST = elementRef();
export const MEG_THOMAS = elementRef({
  key: 'survivor:meg-thomas',
  kind: 'survivor',
  slug: 'meg-thomas',
  name: 'Meg Thomas',
  nameFr: null,
  role: 'survivor',
  owner: null,
});
export const TRAPPER = elementRef({
  key: 'killer:the-trapper',
  kind: 'killer',
  slug: 'the-trapper',
  name: 'The Trapper',
  nameFr: null,
  role: 'killer',
  owner: null,
});
export const BEAR_TRAP = elementRef({
  key: 'power:bear-trap',
  kind: 'power',
  slug: 'bear-trap',
  name: 'Bear Trap',
  nameFr: null,
  role: 'killer',
  owner: { key: TRAPPER.key, kind: 'killer', slug: TRAPPER.slug, name: TRAPPER.name },
});
export const COAL_TOWER = elementRef({
  key: 'map:coal-tower',
  kind: 'map',
  slug: 'coal-tower',
  name: 'Coal Tower',
  nameFr: null,
  role: null,
  owner: null,
});

/** Bloc d'une note donnée, rattaché à un élément. */
export function blockOf(
  id: string,
  patch: PatchRef,
  element: ElementRef | null,
  overrides: Partial<ChangeBlock> = {},
): ChangeBlock {
  return changeBlock({
    id,
    elementPath: element === null ? [] : [element],
    source: sourceRef({
      patchId: patch.id,
      version: patch.version,
      noteId: `note-${patch.id}`,
      sectionPath: ['Changes', element?.name ?? 'General'],
    }),
    lines: [changeLine({ text: `${id} text` })],
    ...overrides,
  });
}

export function stepOf(patch: PatchRef, blocks: ChangeBlock[]): RecapStep {
  return { patch, natures: [...new Set(blocks.flatMap((block) => block.natures))], blocks };
}

export function itemOf(
  element: ElementRef | null,
  category: RecapItem['category'],
  steps: RecapStep[],
  overrides: Partial<RecapItem> = {},
): RecapItem {
  // Contrat : sa catégorie et celles de ses blocs, 'new-content' seulement pour un item nouveau.
  const categories = new Set(steps.flatMap((step) => step.blocks.map((b) => b.category)));
  categories.delete('new-content');
  categories.add(category);
  return {
    key: element?.key ?? `block:${steps[0]?.blocks[0]?.id}`,
    element,
    category,
    categories: CATEGORY_ORDER.filter((key) => categories.has(key)),
    role: element?.role ?? null,
    natures: [...new Set(steps.flatMap((step) => step.natures))],
    isNew: false,
    steps,
    ...overrides,
  };
}

export function facetOf(element: ElementRef, changes: number, bugfixes = 0): RecapFacet {
  return { element, changes, bugfixes };
}

/** Correctifs de 10.3.1 tels que `GET /api/patches/10.3.1/bugfixes` les renvoie. */
export function sampleBugfixGroup(overrides: Partial<BugfixGroup> = {}): BugfixGroup {
  return {
    patch: P1031,
    topics: [
      { key: 'perks', count: 1 },
      { key: 'ui', count: 1 },
    ],
    blocks: [
      blockOf('f-1', P1031, SPRINT_BURST, {
        role: 'bugfix',
        category: 'other',
        topic: 'perks',
        natures: ['fix'],
      }),
      blockOf('f-2', P1031, null, {
        role: 'bugfix',
        category: 'other',
        topic: 'ui',
        natures: ['fix'],
        mentions: [TRAPPER],
      }),
    ],
    ...overrides,
  };
}

/**
 * Récap type : Sprint Burst modifié deux fois (nerf puis buff), Bear Trap une fois (deux blocs de
 * la même section), Coal Tower (neutre), le résumé des correctifs de 10.3.1 (Sprint Burst, puis
 * une mention de The Trapper) et les facettes qui en découlent.
 */
export function sampleRecap(overrides: Partial<Recap> = {}): Recap {
  const sprint = itemOf(SPRINT_BURST, 'perks', [
    stepOf(P1020, [blockOf('s-1', P1020, SPRINT_BURST, { natures: ['nerf'] })]),
    stepOf(P1030, [blockOf('s-2', P1030, SPRINT_BURST, { natures: ['buff'] })]),
  ]);
  const bearTrap = itemOf(BEAR_TRAP, 'killers', [
    stepOf(P1030, [
      blockOf('b-1', P1030, BEAR_TRAP, { category: 'killers', natures: ['rework'] }),
      blockOf('b-2', P1030, BEAR_TRAP, { category: 'killers', natures: ['comfort'] }),
    ]),
  ]);
  const map = itemOf(COAL_TOWER, 'maps', [
    stepOf(P1020, [blockOf('m-1', P1020, COAL_TOWER, { category: 'maps', natures: ['comfort'] })]),
  ]);
  const { patch, topics, blocks } = sampleBugfixGroup();
  // Règles « Clés d'un correctif » et « Thème d'un correctif », écrites à la main : f-1 (Sprint
  // Burst et son propriétaire, thème perks), f-2 (mention de The Trapper, thème ui).
  const bugfixes: BugfixSummary[] = [
    {
      patch,
      topics,
      count: blocks.length,
      keys: [[SPRINT_BURST.key, MEG_THOMAS.key], [TRAPPER.key]],
      categories: ['perks', 'ui'],
    },
  ];
  return {
    interval: interval({ from: '2026-09-15', to: '2026-12-01', fromVersion: null }),
    coverage: {
      floorVersion: '6.0.1',
      floorDate: '2022-08-16',
      gaps: [],
      startsBeforeFloor: false,
    },
    totals: { patches: 3, changes: 5, elements: 3, perks: 1, bugfixes: 2 },
    patches: [
      patchSummary({ ...P1020, chapterNumber: null }),
      patchSummary({ ...P1030 }),
      patchSummary({ ...P1031, chapterNumber: null }),
    ],
    newElements: [],
    // Règle « Facettes » : ordre des types, propriétaires compris.
    facets: [
      facetOf(TRAPPER, 2, 1),
      facetOf(MEG_THOMAS, 2, 1),
      facetOf(BEAR_TRAP, 2),
      facetOf(SPRINT_BURST, 2, 1),
      facetOf(COAL_TOWER, 1),
    ],
    items: [bearTrap, sprint, map],
    bugfixes,
    generatedAt: '2026-12-01T18:00:00Z',
    ...overrides,
  };
}
