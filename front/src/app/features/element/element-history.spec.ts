import { changeBlock, elementRef, patchRef } from '../../../testing/fixtures';
import {
  availableSince,
  changesWithin,
  historyView,
  mentionsOf,
  officialSummary,
  recapActivity,
  resolveInterval,
} from './element-history';
import { facetOf } from '../recap/testing/recap-fixtures';
import { elementDetail, historyEntry } from './testing/element-fixtures';

describe('resolveInterval', () => {
  it('prend la période transmise par l’écran d’origine', () => {
    expect(resolveInterval('2026-09-15', '2026-12-01', null)).toEqual({
      from: '2026-09-15',
      to: '2026-12-01',
      sinceLastGame: false,
    });
  });

  it('reconnaît la dernière partie transmise sans fin', () => {
    expect(resolveInterval('2026-09-15', undefined, '2026-09-15')?.sinceLastGame).toBe(true);
  });

  it('retombe sur la dernière partie mémorisée', () => {
    expect(resolveInterval(undefined, undefined, '2026-10-01')).toEqual({
      from: '2026-10-01',
      to: null,
      sinceLastGame: true,
    });
    expect(resolveInterval(undefined, undefined, null)).toBeNull();
  });

  it('ignore une date mal formée ou une fin avant le début', () => {
    expect(resolveInterval('2026-13-01', undefined, null)).toBeNull();
    expect(resolveInterval('2026-09-15', '2026-09-01', null)?.to).toBeNull();
  });
});

describe('historyView', () => {
  const history = elementDetail().history;
  const ids = (view: ReturnType<typeof historyView>) => view.rows.map((row) => row.entry.patch.id);

  it('masque les PTB et les entrées faites seulement de mentions', () => {
    const view = historyView(history, false, null);

    expect(ids(view)).toEqual(['10.3.0', '10.2.0', '9.0.0']);
    expect(view.hiddenPtb).toBe(1);
    expect(view.markerIndex).toBeNull();
  });

  it('montre les PTB sur demande', () => {
    expect(ids(historyView(history, true, null))).toEqual([
      '10.3.0',
      '10.3.0-ptb',
      '10.2.0',
      '9.0.0',
    ]);
  });

  it('place le repère après les entrées de l’intervalle, bornes incluses', () => {
    const view = historyView(history, false, {
      from: '2026-09-30',
      to: null,
      sinceLastGame: true,
    });

    expect(view.rows.map((row) => row.isNew)).toEqual([true, true, false]);
    expect(view.markerIndex).toBe(2);
  });

  it('met le repère en fin quand tout est récent, en tête quand rien ne l’est', () => {
    expect(
      historyView(history, false, { from: '2020-01-01', to: null, sinceLastGame: true })
        .markerIndex,
    ).toBe(3);
    expect(
      historyView(history, false, { from: '2026-12-01', to: null, sinceLastGame: true })
        .markerIndex,
    ).toBe(0);
  });

  it('ne marque pas comme nouveau un patch postérieur à la fin de la période', () => {
    const view = historyView(history, false, {
      from: '2026-09-01',
      to: '2026-10-01',
      sinceLastGame: false,
    });

    expect(view.rows.map((row) => row.isNew)).toEqual([false, true, false]);
  });
});

describe('changesWithin', () => {
  it('compte les patchs live de l’intervalle porteurs d’un changement', () => {
    const history = [
      ...elementDetail().history,
      historyEntry(
        { id: '10.2.1', version: '10.2.1', date: '2026-10-05', type: 'hotfix' },
        { blocks: [changeBlock({ role: 'bugfix', natures: ['fix'] })] },
      ),
    ];

    expect(changesWithin(history, { from: '2026-09-01', to: null, sinceLastGame: true })).toBe(2);
    expect(changesWithin(history, { from: '2026-12-01', to: null, sinceLastGame: true })).toBe(0);
  });
});

describe('recapActivity', () => {
  const element = elementDetail().element;

  it('lit les changements et correctifs de la facette de l’élément', () => {
    const recap = {
      facets: [facetOf(elementRef({ key: 'perk:autre' }), 5), facetOf(element, 3, 1)],
    };

    expect(recapActivity(recap, element.key)).toEqual({ changes: 3, bugfixes: 1 });
  });

  it('null sans facette, ou sans rien à montrer', () => {
    expect(recapActivity({ facets: [] }, element.key)).toBeNull();
    expect(recapActivity({ facets: [facetOf(element, 0, 0)] }, element.key)).toBeNull();
  });

  it('une facette de correctifs seuls suffit', () => {
    expect(recapActivity({ facets: [facetOf(element, 0, 2)] }, element.key)).toEqual({
      changes: 0,
      bugfixes: 2,
    });
  });
});

describe('mentionsOf', () => {
  it('aplatit les correctifs qui citent l’élément, avec leur patch', () => {
    const mentions = mentionsOf(elementDetail().history, false);

    expect(mentions).toHaveLength(1);
    expect(mentions[0].patch.id).toBe('10.1.2');
    expect(mentions[0].block.id).toBe('fix-1');
  });
});

describe('availableSince', () => {
  it('préfère la date du référentiel, puis la première apparition', () => {
    expect(availableSince(elementDetail())).toBe('2016-06-14');
    expect(availableSince(elementDetail({ releaseDate: null }))).toBe('2022-06-01');
    expect(availableSince(elementDetail({ releaseDate: null, firstSeen: null }))).toBeNull();
    const ptbOnly = patchRef({ id: '10.4.0-ptb', version: '10.4.0', channel: 'ptb', type: 'ptb' });
    expect(availableSince(elementDetail({ releaseDate: null, firstSeen: ptbOnly }))).toBeNull();
  });
});

describe('officialSummary', () => {
  it('suit la langue de l’interface et balise la langue réelle du texte', () => {
    const summary = elementDetail().officialSummary;

    expect(officialSummary(summary, 'fr')?.lang).toBe('fr');
    expect(officialSummary(summary, 'en')?.lang).toBe('en');
    expect(officialSummary({ en: 'Text', fr: null }, 'fr')).toEqual({ text: 'Text', lang: 'en' });
    expect(officialSummary({ en: null, fr: ' ' }, 'fr')).toBeNull();
  });
});
