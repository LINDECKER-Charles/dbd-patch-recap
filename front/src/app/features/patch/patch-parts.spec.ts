import type {
  BlockRole,
  Category,
  PatchDetail,
  PatchSection,
  SourceNoteRef,
} from '../../core/api/contract';
import { changeBlock, elementRef, patchRef, patchSummary } from '../../../testing/fixtures';
import {
  buildPatchParts,
  citedElements,
  initiallyExpanded,
  isSectionNote,
  noteAsSource,
  partContaining,
} from './patch-parts';

let blockSeq = 0;

function section(role: BlockRole, category: Category, blocks = 1): PatchSection {
  return {
    path: [role, category],
    role,
    category,
    blocks: Array.from({ length: blocks }, () => changeBlock({ id: `b-${++blockSeq}`, role })),
  };
}

function detail(sections: PatchSection[], overrides: Partial<PatchDetail> = {}): PatchDetail {
  return {
    patch: patchSummary(),
    notes: [],
    previous: null,
    next: null,
    sections,
    ...overrides,
  };
}

describe('buildPatchParts', () => {
  it('garde l’ordre de la note et regroupe les sections consécutives', () => {
    const parts = buildPatchParts(
      detail([
        section('change', 'killers', 2),
        section('change', 'killers'),
        section('change', 'perks'),
        section('bugfix', 'killers', 3),
        section('bugfix', 'perks'),
        section('ptb-delta', 'perks'),
        section('change', 'maps'),
        section('known-issue', 'other'),
      ]),
    );

    expect(
      parts.map((part) =>
        part.kind === 'open'
          ? `open:${part.category}:${part.blockCount}`
          : `folded:${part.role}:${part.blockCount}:${part.openByDefault}`,
      ),
    ).toEqual([
      'open:killers:3',
      'open:perks:1',
      'folded:bugfix:4:false',
      'folded:ptb-delta:1:false',
      'open:maps:1',
      'folded:known-issue:1:false',
    ]);
    expect(parts[0].sections).toHaveLength(2);
  });

  it('omet les sections vides', () => {
    expect(buildPatchParts(detail([section('change', 'perks', 0)]))).toEqual([]);
  });

  it('ouvre les correctifs d’un hotfix, pas ses autres replis', () => {
    const parts = buildPatchParts(
      detail([section('change', 'perks'), section('bugfix', 'perks'), section('meta', 'other')], {
        patch: patchSummary({ type: 'hotfix' }),
      }),
    );

    expect(parts.filter((part) => part.kind === 'folded').map((p) => p.openByDefault)).toEqual([
      true,
      false,
    ]);
  });

  it('ouvre les seuls correctifs d’une note sans changement', () => {
    const parts = buildPatchParts(detail([section('bugfix', 'perks'), section('meta', 'other')]));

    expect(parts.map((part) => part.kind === 'folded' && part.openByDefault)).toEqual([
      true,
      false,
    ]);
  });
});

describe('blocs meta d’une section de changements', () => {
  it('sont des notes de section, hors du compte de la partie', () => {
    const changes = section('change', 'perks', 2);
    const note = changeBlock({ id: 'meta-1', role: 'meta' });
    const withNote: PatchSection = {
      ...changes,
      blocks: [changes.blocks[0], note, changes.blocks[1]],
    };
    const parts = buildPatchParts(detail([withNote, section('change', 'perks')]));

    expect(parts).toHaveLength(1);
    expect(parts[0].blockCount).toBe(3);
    expect(isSectionNote(note, withNote)).toBe(true);
    expect(isSectionNote(changes.blocks[0], withNote)).toBe(false);
  });

  it('gardent leur compte dans le repli « Informations »', () => {
    const [part] = buildPatchParts(detail([section('meta', 'other', 2)]));

    expect(part.blockCount).toBe(2);
    expect(isSectionNote(section('meta', 'other').blocks[0], section('meta', 'other'))).toBe(false);
  });
});

describe('initiallyExpanded', () => {
  it('ajoute le repli qui contient le changement visé', () => {
    const parts = buildPatchParts(
      detail([section('change', 'perks'), section('bugfix', 'perks', 2)]),
    );
    const target = parts[1].sections[0].blocks[1].id;

    expect(partContaining(parts, target)?.key).toBe(parts[1].key);
    expect([...initiallyExpanded(parts, target)]).toEqual([parts[1].key]);
    expect([...initiallyExpanded(parts, null)]).toEqual([]);
    expect([...initiallyExpanded(parts, 'inconnu')]).toEqual([]);
  });
});

describe('citedElements', () => {
  it('écarte l’élément de la carte et les doublons', () => {
    const shown = elementRef();
    const other = elementRef({ key: 'perk:dead-hard', slug: 'dead-hard', name: 'Dead Hard' });
    const block = changeBlock({ elementPath: [shown], mentions: [shown, other, other] });

    expect(citedElements(block)).toEqual([other]);
  });
});

describe('noteAsSource', () => {
  it('présente une note comme une source sans chemin de section', () => {
    const note: SourceNoteRef = {
      id: '5123456789',
      kind: 'main',
      title: '10.3.0 | Doomed Course Patch Notes',
      url: 'https://store.steampowered.com/news/app/381210/view/5123456789',
      source: 'steam',
      publishedAt: '2026-11-18T15:00:00Z',
      archivedAt: '2026-11-18T16:02:00Z',
      online: false,
    };

    expect(noteAsSource(note, patchRef())).toEqual({
      patchId: '10.3.0',
      version: '10.3.0',
      noteId: '5123456789',
      sectionPath: [],
      url: note.url,
      source: 'steam',
      publishedAt: note.publishedAt,
      archivedAt: note.archivedAt,
      online: false,
    });
  });
});

describe('sections qui ne portent que des notes', () => {
  function sectionAt(path: string[], category: Category, roles: BlockRole[]): PatchSection {
    return {
      path,
      role: 'change',
      category,
      blocks: roles.map((role) => changeBlock({ id: `b-${++blockSeq}`, role })),
    };
  }

  it('suivent la section qu’elles introduisent, sans partie à zéro changement', () => {
    const intro = sectionAt(['Content Updates'], 'other', ['meta']);
    const perks = sectionAt(['Content Updates', 'Survivor Perk Updates'], 'perks', [
      'change',
      'change',
    ]);
    const parts = buildPatchParts(detail([intro, perks]));

    expect(parts).toHaveLength(1);
    expect(parts[0]).toMatchObject({ kind: 'open', category: 'perks', blockCount: 2 });
    expect(parts[0].sections).toEqual([intro, perks]);
  });

  it('s’enchaînent sur plusieurs niveaux et se rangent dans la partie déjà ouverte', () => {
    const first = sectionAt(['A'], 'other', ['meta']);
    const second = sectionAt(['A', 'B'], 'other', ['meta']);
    const leaf = sectionAt(['A', 'B', 'C'], 'perks', ['change']);
    const before = sectionAt(['Z'], 'perks', ['change']);
    const parts = buildPatchParts(detail([before, first, second, leaf]));

    expect(parts).toHaveLength(1);
    expect(parts[0].sections).toEqual([before, first, second, leaf]);
    expect(parts[0].blockCount).toBe(2);
  });

  it('restent seules, comptées zéro, quand aucune section ne les prolonge', () => {
    const lone = sectionAt(['Intro'], 'other', ['meta']);
    const elsewhere = sectionAt(['Autre', 'Chemin'], 'perks', ['change']);
    const parts = buildPatchParts(detail([lone, elsewhere]));

    expect(parts.map((part) => part.blockCount)).toEqual([0, 1]);
  });
});
