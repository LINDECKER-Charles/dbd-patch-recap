import {
  changeBlock,
  changeLine,
  elementRef,
  patchRef,
  sourceRef,
} from '../../../../testing/fixtures';
import type { ElementDetail, HistoryEntry, PatchRef } from '../../../core/api/contract';

/** Jeux de données de la fiche élément, réservés aux tests de la feature. */
export function historyEntry(
  patch: Partial<PatchRef>,
  overrides: Partial<HistoryEntry> = {},
): HistoryEntry {
  const ref = patchRef(patch);
  return {
    patch: ref,
    natures: ['nerf'],
    blocks: [
      changeBlock({
        id: `${ref.id}-1`,
        source: sourceRef({ patchId: ref.id, version: ref.version }),
      }),
    ],
    mentions: [],
    ...overrides,
  };
}

export function elementDetail(overrides: Partial<ElementDetail> = {}): ElementDetail {
  return {
    element: elementRef(),
    owner: elementRef({
      key: 'survivor:meg-thomas',
      kind: 'survivor',
      slug: 'meg-thomas',
      name: 'Meg Thomas',
      nameFr: null,
      owner: null,
    }),
    children: [],
    aliases: [
      { name: 'Sprint', until: patchRef({ id: '7.0.0', version: '7.0.0', date: '2023-06-13' }) },
    ],
    firstSeen: patchRef({ id: '6.0.1', version: '6.0.1', date: '2022-06-01', type: 'hotfix' }),
    releaseDate: '2016-06-14',
    officialSummary: {
      en: 'Meg starts the trial with a burst of speed.',
      fr: 'Meg commence le procès avec une pointe de vitesse.',
    },
    currentState: {
      patch: patchRef({ id: '10.3.0', version: '10.3.0', date: '2026-11-18' }),
      lines: ['Break into a sprint at 150% of your normal running speed for 3 seconds.'],
    },
    currentStateGap: null,
    documentedSince: '6.0.1',
    media: { portrait: null, render: null, background: null, views: [] },
    history: [
      historyEntry({ id: '10.3.0', version: '10.3.0', date: '2026-11-18' }),
      historyEntry(
        { id: '10.3.0-ptb', version: '10.3.0', channel: 'ptb', type: 'ptb', date: '2026-10-28' },
        { natures: ['buff'] },
      ),
      historyEntry({ id: '10.2.0', version: '10.2.0', date: '2026-09-30', type: 'mid-chapter' }),
      historyEntry(
        { id: '10.1.2', version: '10.1.2', date: '2026-09-10', type: 'bugfix' },
        {
          natures: ['fix'],
          blocks: [],
          mentions: [
            changeBlock({
              id: 'fix-1',
              role: 'bugfix',
              natures: ['fix'],
              lines: [
                changeLine({
                  text: 'Fixed an issue where Sprint Burst could activate while exhausted.',
                  status: 'unknown',
                  previousValue: null,
                }),
              ],
              source: sourceRef({ patchId: '10.1.2', version: '10.1.2', online: false }),
            }),
          ],
        },
      ),
      historyEntry({ id: '9.0.0', version: '9.0.0', date: '2025-06-10' }),
    ],
    ...overrides,
  };
}
