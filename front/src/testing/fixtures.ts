import type {
  ChangeBlock,
  ChangeLine,
  ElementRef,
  Interval,
  NetState,
  PatchRef,
  PatchSummary,
  SourceRef,
} from '../app/core/api/contract';

export function patchRef(overrides: Partial<PatchRef> = {}): PatchRef {
  return {
    id: '10.3.0',
    version: '10.3.0',
    channel: 'live',
    type: 'chapter',
    name: 'Doomed Course',
    date: '2026-11-18',
    ...overrides,
  };
}

export function patchSummary(overrides: Partial<PatchSummary> = {}): PatchSummary {
  return {
    ...patchRef(),
    complete: true,
    changeCount: 48,
    bugfixCount: 12,
    categories: [
      { key: 'perks', count: 20 },
      { key: 'killers', count: 15 },
      { key: 'maps', count: 8 },
      { key: 'ui', count: 5 },
    ],
    newContent: [
      { kind: 'killer', count: 1 },
      { kind: 'survivor', count: 1 },
      { kind: 'perk', count: 6 },
    ],
    chapterNumber: '47',
    keyart: null,
    relatedPtbId: '10.3.0-ptb',
    relatedLiveId: null,
    ...overrides,
  };
}

export function elementRef(overrides: Partial<ElementRef> = {}): ElementRef {
  return {
    key: 'perk:sprint-burst',
    kind: 'perk',
    slug: 'sprint-burst',
    name: 'Sprint Burst',
    nameFr: 'Sprint',
    role: 'survivor',
    owner: { key: 'survivor:meg-thomas', kind: 'survivor', slug: 'meg-thomas', name: 'Meg Thomas' },
    icon: null,
    ...overrides,
  };
}

/**
 * Objet de survivant propriétaire de ses add-ons (docs/api.md, `RecapFacet.element`) : `owner.kind`
 * vaut `item` et le rôle de l'add-on est celui de l'objet.
 */
export function itemOwnedAddon(): { item: ElementRef; addon: ElementRef } {
  const item = elementRef({
    key: 'item:fog-vial',
    kind: 'item',
    slug: 'fog-vial',
    name: 'Fog Vial',
    nameFr: null,
    role: 'survivor',
    owner: null,
  });
  const addon = elementRef({
    key: 'addon:murky-reagent',
    kind: 'addon',
    slug: 'murky-reagent',
    name: 'Murky Reagent',
    nameFr: null,
    role: 'survivor',
    owner: { key: item.key, kind: item.kind, slug: item.slug, name: item.name },
  });
  return { item, addon };
}

export function sourceRef(overrides: Partial<SourceRef> = {}): SourceRef {
  return {
    patchId: '10.3.0',
    version: '10.3.0',
    noteId: '5123456789',
    sectionPath: ['Survivor Perks', 'Sprint Burst'],
    url: 'https://store.steampowered.com/news/app/381210/view/5123456789',
    source: 'steam',
    publishedAt: '2026-11-18T15:00:00Z',
    archivedAt: '2026-11-18T16:02:00Z',
    online: true,
    ...overrides,
  };
}

export function changeLine(overrides: Partial<ChangeLine> = {}): ChangeLine {
  return {
    text: 'Increased the Exhausted duration to 60 seconds (was 50 seconds).',
    depth: 0,
    status: 'delta',
    previousValue: '50 seconds',
    devNote: false,
    heading: false,
    ...overrides,
  };
}

export function changeBlock(overrides: Partial<ChangeBlock> = {}): ChangeBlock {
  return {
    id: '5123456789-12',
    role: 'change',
    category: 'perks',
    topic: null,
    natures: ['nerf'],
    elementPath: [elementRef()],
    mentions: [],
    deferred: false,
    lines: [changeLine()],
    source: sourceRef(),
    ...overrides,
  };
}

export function interval(overrides: Partial<Interval> = {}): Interval {
  return {
    from: '2026-09-15',
    to: '2026-12-01',
    fromVersion: '10.1.0',
    toVersion: '10.3.1',
    toIsLatest: true,
    ...overrides,
  };
}

export function netState(overrides: Partial<NetState> = {}): NetState {
  return {
    element: elementRef(),
    interval: interval(),
    before: {
      patch: patchRef({ id: '10.1.0', version: '10.1.0', date: '2026-09-01' }),
      segments: [
        { text: 'Become Exhausted for ', op: 'equal' },
        { text: '40 seconds', op: 'delete' },
        { text: '.', op: 'equal' },
      ],
    },
    after: {
      patch: patchRef({ id: '10.3.1', version: '10.3.1', date: '2026-12-01', type: 'bugfix' }),
      segments: [
        { text: 'Become Exhausted for ', op: 'equal' },
        { text: '60 seconds', op: 'insert' },
        { text: '.', op: 'equal' },
      ],
    },
    beforeGap: null,
    afterGap: null,
    introducedIn: null,
    documentedSince: '6.0.1',
    steps: [
      {
        patch: patchRef({ id: '10.2.0', version: '10.2.0', type: 'mid-chapter' }),
        natures: ['nerf'],
        blocks: [
          changeBlock({
            id: 'a-1',
            lines: [changeLine({ text: 'Exhausted duration 40 → 50 seconds.' })],
          }),
        ],
      },
      {
        patch: patchRef(),
        natures: ['nerf'],
        blocks: [changeBlock({ id: 'b-1' })],
      },
    ],
    ...overrides,
  };
}
