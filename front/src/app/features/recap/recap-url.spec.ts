import { EMPTY_RECAP_URL_STATE, parseRecapUrl, recapUrlParams } from './recap-url';

describe('URL du récap', () => {
  it('lit la période, la vue et les filtres en français', () => {
    const state = parseRecapUrl({
      from: '2026-09-15',
      to: '2026-12-01',
      view: 'chrono',
      role: 'tueur',
      natures: 'nerf,correctif',
      categories: 'competences,tueurs',
      elements: 'killer:the-trapper,perk:sprint-burst',
      ptb: '1',
      bugfixes: '0',
    });

    expect(state).toEqual({
      from: '2026-09-15',
      fromVersion: null,
      to: '2026-12-01',
      view: 'chrono',
      role: 'killer',
      natures: ['nerf', 'fix'],
      categories: ['killers', 'perks'],
      elements: ['killer:the-trapper', 'perk:sprint-burst'],
      ptb: true,
      bugfixes: false,
      step: 'results',
    });
  });

  it('chronologie par défaut : seule la vue état net s’écrit', () => {
    expect(parseRecapUrl({}).view).toBe('chrono');
    expect(parseRecapUrl({ view: 'net' }).view).toBe('net');
    expect(recapUrlParams({ ...EMPTY_RECAP_URL_STATE, view: 'net' })).toEqual(
      expect.objectContaining({ vue: 'net' }),
    );
    expect(recapUrlParams(EMPTY_RECAP_URL_STATE)).toEqual(expect.objectContaining({ vue: null }));
  });

  it('étape des filtres : lue et écrite en français, absente pour les résultats', () => {
    const state = parseRecapUrl({ from: '2026-09-15', step: 'filtres' });

    expect(state.step).toBe('filters');
    expect(recapUrlParams(state)).toEqual(expect.objectContaining({ etape: 'filtres' }));
    expect(recapUrlParams({ ...state, step: 'results' })).toEqual(
      expect.objectContaining({ etape: null }),
    );
    expect(parseRecapUrl({ step: 'resultats' }).step).toBe('results');
  });

  it('ignore les valeurs inconnues ou mal formées', () => {
    expect(
      parseRecapUrl({
        from: '2026-02-30',
        fromVersion: '<script>',
        to: 'demain',
        view: 'liste',
        role: 'admin',
        natures: 'nerf,inconnue',
        categories: 'rien',
        elements: 'pas une clé',
        ptb: 'oui',
      }),
    ).toEqual({ ...EMPTY_RECAP_URL_STATE, natures: ['nerf'] });
  });

  it('éléments : garde l’ordre du choix, sans doublon ni clé mal formée', () => {
    expect(
      parseRecapUrl({
        elements: ' perk:sprint-burst ,killer:the-trapper,,perk:sprint-burst,KILLER:x,map: ',
      }).elements,
    ).toEqual(['perk:sprint-burst', 'killer:the-trapper']);
  });

  it('lit encore l’ancien paramètre element (liens partagés) et ne l’écrit plus', () => {
    const legacy = parseRecapUrl({ legacyElement: 'perk:sprint-burst' });

    expect(legacy.elements).toEqual(['perk:sprint-burst']);
    expect(recapUrlParams(legacy)).toEqual(
      expect.objectContaining({ elements: 'perk:sprint-burst', element: null }),
    );
    expect(recapUrlParams({ ...legacy, elements: [] })).toEqual(
      expect.objectContaining({ elements: null, element: null }),
    );
    expect(
      parseRecapUrl({ elements: 'killer:the-trapper', legacyElement: 'perk:sprint-burst' })
        .elements,
    ).toEqual(['killer:the-trapper']);
  });

  it('préfère la date à la version de début', () => {
    expect(parseRecapUrl({ from: '2026-09-15', fromVersion: '10.2.0' }).fromVersion).toBeNull();
    expect(parseRecapUrl({ fromVersion: '10.2.2B' }).fromVersion).toBe('10.2.2b');
  });

  it('écrit une URL sans les valeurs par défaut et se relit à l’identique', () => {
    const state = parseRecapUrl({
      fromVersion: '10.2.0',
      natures: 'buff',
      role: 'tous',
      elements: 'killer:the-trapper,perk:sprint-burst',
    });
    const params = recapUrlParams(state);

    expect(params).toEqual({
      debut: null,
      debutVersion: '10.2.0',
      fin: null,
      vue: null,
      role: 'tous',
      nature: 'buff',
      cat: null,
      elements: 'killer:the-trapper,perk:sprint-burst',
      element: null,
      ptb: null,
      correctifs: null,
      etape: null,
    });
    expect(
      parseRecapUrl({
        fromVersion: params['debutVersion'],
        role: params['role'],
        natures: params['nature'],
        elements: params['elements'],
      }),
    ).toEqual(state);
  });
});
