import type { PatchSummary } from '../../core/api/contract';
import { patchSummary } from '../../../testing/fixtures';
import {
  buildJournal,
  filterTimeline,
  type JournalEntry,
  parsePtbFlag,
  parseTypeFilter,
  serializeTypeFilter,
  sortNewestFirst,
} from './timeline-journal';

function patch(id: string, date: string, overrides: Partial<PatchSummary> = {}): PatchSummary {
  return patchSummary({ id, version: id, date, type: 'hotfix', ...overrides });
}

/** Lecture compacte du journal : `M:2026-12`, `[a,b]`, `DP`, `INC`. */
function outline(entries: readonly JournalEntry[]): string[] {
  return entries.map((entry) => {
    switch (entry.kind) {
      case 'month':
        return `M:${entry.date.slice(0, 7)}`;
      case 'patches':
        return `[${entry.patches.map((p) => p.id).join(',')}]`;
      case 'last-game':
        return 'DP';
      case 'incomplete':
        return 'INC';
    }
  });
}

const DECEMBER_A = patch('10.3.2', '2026-12-05');
const DECEMBER_B = patch('10.3.1', '2026-12-01');
const NOVEMBER_A = patch('10.3.0', '2026-11-18', { type: 'chapter' });
const NOVEMBER_B = patch('10.2.2', '2026-11-03');
const PATCHES = [DECEMBER_A, DECEMBER_B, NOVEMBER_A, NOVEMBER_B];

describe('buildJournal', () => {
  it('groupe par mois sans repère quand aucune date n’est mémorisée', () => {
    expect(outline(buildJournal(PATCHES, null))).toEqual([
      'M:2026-12',
      '[10.3.2,10.3.1]',
      'M:2026-11',
      '[10.3.0,10.2.2]',
    ]);
  });

  it('coupe la liste au milieu d’un mois, sans nouveau titre', () => {
    expect(outline(buildJournal(PATCHES, '2026-12-03'))).toEqual([
      'M:2026-12',
      '[10.3.2]',
      'DP',
      '[10.3.1]',
      'M:2026-11',
      '[10.3.0,10.2.2]',
    ]);
  });

  it('pose le repère avant le titre du mois suivant à une frontière de mois', () => {
    expect(outline(buildJournal(PATCHES, '2026-11-25'))).toEqual([
      'M:2026-12',
      '[10.3.2,10.3.1]',
      'DP',
      'M:2026-11',
      '[10.3.0,10.2.2]',
    ]);
  });

  it('garde au-dessus un patch publié le jour même (début inclus)', () => {
    const entries = outline(buildJournal(PATCHES, '2026-12-01'));

    expect(entries.slice(0, 3)).toEqual(['M:2026-12', '[10.3.2,10.3.1]', 'DP']);
  });

  it('met le repère en tête quand rien n’est sorti depuis', () => {
    expect(outline(buildJournal(PATCHES, '2026-12-07'))[0]).toBe('DP');
  });

  it('omet le repère quand tous les patchs sont postérieurs', () => {
    expect(outline(buildJournal(PATCHES, '2020-01-01'))).not.toContain('DP');
  });

  it('signale le début des notes incomplètes', () => {
    const older = [
      patch('6.0.1', '2022-06-16'),
      patch('6.0.0', '2022-06-07', { complete: false }),
      patch('5.7.2', '2022-05-24', { complete: false }),
    ];

    expect(outline(buildJournal(older, null))).toEqual([
      'M:2022-06',
      '[6.0.1]',
      'INC',
      '[6.0.0]',
      'M:2022-05',
      '[5.7.2]',
    ]);
  });

  it('rend une liste vide sans entrée', () => {
    expect(buildJournal([], '2026-12-01')).toEqual([]);
  });
});

describe('filterTimeline', () => {
  const ptb = patch('10.3.0-ptb', '2026-10-28', { channel: 'ptb', type: 'ptb' });
  const all = [DECEMBER_A, NOVEMBER_A, ptb];

  it('masque les PTB tant que la bascule est éteinte', () => {
    expect(filterTimeline(all, { types: [], showPtb: false })).toEqual([DECEMBER_A, NOVEMBER_A]);
    expect(filterTimeline(all, { types: [], showPtb: true })).toEqual(all);
  });

  it('filtre les patchs live par type ; les PTB ne suivent que leur bascule', () => {
    expect(filterTimeline(all, { types: ['chapter'], showPtb: false })).toEqual([NOVEMBER_A]);
    expect(filterTimeline(all, { types: ['chapter'], showPtb: true })).toEqual([NOVEMBER_A, ptb]);
  });
});

describe('sortNewestFirst', () => {
  it('trie par date décroissante en gardant l’ordre de l’API à date égale', () => {
    const live = patch('10.3.0', '2026-11-18');
    const sameDay = patch('10.3.0-hotfix', '2026-11-18');

    expect(sortNewestFirst([NOVEMBER_B, live, sameDay, DECEMBER_A]).map((p) => p.id)).toEqual([
      '10.3.2',
      '10.3.0',
      '10.3.0-hotfix',
      '10.2.2',
    ]);
  });
});

describe('Paramètres d’URL', () => {
  it('lit et écrit les types en slugs français, dans l’ordre des options', () => {
    expect(parseTypeFilter('hotfix,chapitre,inconnu,ptb')).toEqual(['chapter', 'hotfix']);
    expect(parseTypeFilter(null)).toEqual([]);
    expect(serializeTypeFilter(['hotfix', 'mid-chapter'])).toBe('mi-chapitre,hotfix');
    expect(serializeTypeFilter([])).toBeNull();
  });

  it('lit la bascule PTB, sinon laisse la préférence décider', () => {
    expect(parsePtbFlag('1')).toBe(true);
    expect(parsePtbFlag('0')).toBe(false);
    expect(parsePtbFlag('oui')).toBeNull();
    expect(parsePtbFlag(null)).toBeNull();
  });
});
