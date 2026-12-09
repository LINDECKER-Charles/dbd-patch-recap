import { changeBlock, changeLine, netState, patchRef } from '../../../../testing/fixtures';
import { render, textOf } from '../../../../testing/test-providers';
import { NetStateView } from './etat-net';

describe('NetStateView', () => {
  it('compare avant et après, suppressions et insertions annoncées', async () => {
    const fixture = await render(NetStateView, { state: netState(), headingLevel: 1 });
    const root = fixture.nativeElement as HTMLElement;
    const heading = root.querySelector('h1') as HTMLElement;

    expect(textOf(heading)).toBe('Sprint Burst');
    expect(heading.getAttribute('lang')).toBe('en');
    expect(root.querySelector('section')?.getAttribute('aria-labelledby')).toBe(heading.id);
    expect(textOf(root.querySelector('del'))).toBe('40 seconds');
    expect(textOf(root.querySelector('ins'))).toBe('60 seconds');
    expect(root.querySelectorAll('.pr-etat__colonnes .sr-only').length).toBe(4);
  });

  it('donne le nom français sous le titre anglais', async () => {
    const fixture = await render(NetStateView, { state: netState(), headingLevel: 2 });

    expect(textOf(fixture.nativeElement.querySelector('h2 + .app-nom-fr'))).toBe('Sprint');
  });

  it('ne donne pas le nom français en interface anglaise', async () => {
    const fixture = await render(NetStateView, { state: netState(), headingLevel: 2 }, 'en');

    expect(fixture.nativeElement.querySelector('.app-nom-fr')).toBeNull();
  });

  it('dit quand aucun texte complet n’a été publié avant la période', async () => {
    const fixture = await render(NetStateView, {
      state: netState({ before: null, beforeGap: 'undocumented' }),
    });

    expect(textOf(fixture.nativeElement.querySelector('.app-non-documente'))).toBe(
      'Aucun texte complet publié avant la période',
    );
  });

  it('dit quand aucun texte complet n’a été publié jusqu’à la fin de la période', async () => {
    const state = netState({ after: null, afterGap: 'undocumented' });
    const fixture = await render(NetStateView, { state });

    expect(textOf(fixture.nativeElement.querySelector('.app-non-documente'))).toBe(
      'Aucun texte complet publié jusqu’à la fin de la période',
    );
  });

  it('dit en anglais qu’aucun texte complet n’a été publié à la fin de la période', async () => {
    const state = netState({ after: null, afterGap: 'undocumented' });
    const fixture = await render(NetStateView, { state }, 'en');

    expect(textOf(fixture.nativeElement.querySelector('.app-non-documente'))).toBe(
      'No full text published by the end of this period',
    );
  });

  it('un texte avant sans texte après ne parle plus du plancher des notes', async () => {
    const fixture = await render(NetStateView, {
      state: netState({ after: null, afterGap: 'undocumented', documentedSince: '6.0.1' }),
    });

    expect(textOf(fixture.nativeElement)).not.toContain('6.0.1');
  });

  it('compte les étapes en modifications, pas en changements', async () => {
    const fixture = await render(NetStateView, { state: netState() });

    expect(textOf(fixture.nativeElement.querySelector('.pr-compte'))).toMatch(
      /modifications? entre/,
    );
  });

  it('un élément apparu dans l’intervalle est absent avant, pas non documenté', async () => {
    const introducedIn = patchRef({ id: '10.3.0', version: '10.3.0' });
    const fixture = await render(NetStateView, {
      state: netState({ before: null, beforeGap: 'introduced', introducedIn }),
    });

    expect(textOf(fixture.nativeElement.querySelector('.app-non-documente'))).toBe(
      'Absent avant 10.3.0',
    );
  });

  it('dit en anglais qu’un élément n’existait pas avant', async () => {
    const introducedIn = patchRef({ id: '10.3.0', version: '10.3.0' });
    const fixture = await render(
      NetStateView,
      { state: netState({ before: null, beforeGap: 'introduced', introducedIn }) },
      'en',
    );

    expect(textOf(fixture.nativeElement.querySelector('.app-non-documente'))).toBe(
      'Not in the game before 10.3.0',
    );
  });

  it('distingue les deux raisons quand aucun côté n’a de texte', async () => {
    const fixture = await render(NetStateView, {
      state: netState({
        before: null,
        after: null,
        beforeGap: 'undocumented',
        afterGap: 'outdated',
      }),
    });
    const reasons = [
      ...(fixture.nativeElement as HTMLElement).querySelectorAll('.app-non-documente'),
    ].map((node) => textOf(node));

    expect(reasons).toEqual([
      'Aucun texte complet publié avant la période',
      'Dernier texte complet dépassé par des changements partiels',
    ]);
  });

  it('une seule phrase quand les deux côtés manquent pour la même raison', async () => {
    const fixture = await render(NetStateView, {
      state: netState({
        before: null,
        after: null,
        beforeGap: 'undocumented',
        afterGap: 'undocumented',
      }),
    });

    const reasons = fixture.nativeElement.querySelectorAll('.app-non-documente');

    expect(reasons.length).toBe(1);
    expect(textOf(reasons[0])).toBe('Aucun texte complet publié');
  });

  it('la fin de l’intervalle est la dernière étape, même après le dernier texte complet', async () => {
    const base = netState({
      interval: { ...netState().interval, fromVersion: null, toVersion: null },
    });
    const late = patchRef({ id: '10.4.0', version: '10.4.0', date: '2026-12-20' });
    const fixture = await render(NetStateView, {
      state: {
        ...base,
        steps: [
          ...base.steps,
          { patch: late, natures: ['nerf'], blocks: [changeBlock({ id: 'c-1' })] },
        ],
      },
    });

    expect(textOf(fixture.nativeElement.querySelector('.pr-compte'))).toBe(
      '3 modifications entre 10.1.0 et 10.4.0',
    );
  });

  it('marque une étape PTB, qui partage sa version avec l’étape live', async () => {
    const ptb = patchRef({ id: '10.3.0-ptb', version: '10.3.0', channel: 'ptb', type: 'ptb' });
    const base = netState();
    const fixture = await render(NetStateView, {
      state: {
        ...base,
        steps: [
          { patch: ptb, natures: ['nerf'], blocks: [changeBlock({ id: 'p-1' })] },
          ...base.steps,
        ],
      },
    });
    const steps = (fixture.nativeElement as HTMLElement).querySelectorAll('.pr-etapes > li');

    expect(textOf(steps[0].querySelector('.pr-patch'))).toBe('PTB');
    expect(steps[1].querySelector('.pr-patch')).toBeNull();
  });

  it('rend les lignes d’une étape comme une carte : titre omis, contexte grisé, note étiquetée', async () => {
    const block = changeBlock({
      id: 'c-1',
      deferred: true,
      lines: [
        changeLine({ text: 'Sprint Burst:', heading: true }),
        changeLine({ text: 'You basic-vault Windows 15/20/25% faster.', status: 'context' }),
        changeLine({ text: 'Dev note: too strong in chases.', devNote: true }),
      ],
    });
    const fixture = await render(NetStateView, {
      state: netState({
        steps: [{ patch: patchRef(), natures: ['nerf'], blocks: [block] }],
      }),
    });
    const step = (fixture.nativeElement as HTMLElement).querySelector('.pr-etapes > li');
    const notes = [...(step?.querySelectorAll('.app-note') ?? [])];

    expect(notes.map((note) => textOf(note))).toEqual([
      'You basic-vault Windows 15/20/25% faster.',
      'Dev note: too strong in chases.',
    ]);
    expect(notes[0].classList).toContain('app-note--contexte');
    expect(notes[1].classList).toContain('app-note--dev');
    expect(textOf(step?.querySelector('.app-note__etiquette'))).toBe('Note des développeurs');
    expect(textOf(step?.querySelector('.app-differe'))).toBe('Annoncé pour une version ultérieure');
    expect(step?.querySelector('.app-notes')?.getAttribute('lang')).toBe('en');
  });
});
