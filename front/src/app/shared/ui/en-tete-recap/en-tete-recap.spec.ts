import { interval } from '../../../../testing/fixtures';
import { render, textOf } from '../../../../testing/test-providers';
import { NBSP } from '../../../core/format/format';
import { RecapHeader } from './en-tete-recap';

const TOTALS = { patches: 4, changes: 1250, elements: 80, perks: 0, bugfixes: 30 };

describe('RecapHeader', () => {
  it('titre la période par sa date de début et omet les totaux nuls', async () => {
    const fixture = await render(RecapHeader, { interval: interval(), totals: TOTALS });
    const root = fixture.nativeElement as HTMLElement;

    expect(root.querySelectorAll('h1')).toHaveLength(1);
    expect(root.querySelector('h1 time')?.getAttribute('datetime')).toBe('2026-09-15');
    expect(textOf(root.querySelector('h1'))).toBe(`15${NBSP}sept.${NBSP}2026`);
    expect(textOf(root.querySelector('.pr-recap__bilan'))).toBe(
      `4${NBSP}patchs${NBSP}· 1${NBSP}250${NBSP}changements`,
    );
  });

  it('n’offre « Relancer » que hors période de dernière partie', async () => {
    const fixture = await render(RecapHeader, {
      interval: interval(),
      totals: TOTALS,
      sinceLastGame: true,
    });
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('.pr-btn--principal')).toBeNull();

    fixture.componentRef.setInput('showRelaunch', true);
    await fixture.whenStable();
    expect(root.querySelectorAll('.pr-btn--principal')).toHaveLength(1);
  });

  it('masque la bascule de vue à la demande (étape des filtres)', async () => {
    const fixture = await render(RecapHeader, { interval: interval(), totals: TOTALS });
    const root = fixture.nativeElement as HTMLElement;
    expect(textOf(root.querySelector('.pr-btn--discret'))).toBe('Vue état net');

    fixture.componentRef.setInput('showViewToggle', false);
    await fixture.whenStable();
    expect(root.querySelector('.pr-btn--discret')).toBeNull();
  });

  it('dit qu’aucun patch n’est sorti depuis', async () => {
    const fixture = await render(RecapHeader, {
      interval: interval(),
      totals: { patches: 0, changes: 0, elements: 0, perks: 0, bugfixes: 0 },
    });

    expect(textOf(fixture.nativeElement.querySelector('.pr-recap__bilan'))).toBe(
      'Aucun patch publié depuis.',
    );
  });

  const EMPTY = { patches: 0, changes: 0, elements: 0, perks: 0, bugfixes: 0 };

  it('dit qu’aucun patch n’est sorti sur la période quand elle est close', async () => {
    const fixture = await render(RecapHeader, {
      interval: interval({ toIsLatest: false }),
      totals: EMPTY,
    });

    expect(textOf(fixture.nativeElement.querySelector('.pr-recap__bilan'))).toBe(
      'Aucun patch publié sur la période.',
    );
  });

  it('dit en anglais qu’aucun patch n’est sorti sur la période close', async () => {
    const fixture = await render(
      RecapHeader,
      { interval: interval({ toIsLatest: false }), totals: EMPTY },
      'en',
    );

    expect(textOf(fixture.nativeElement.querySelector('.pr-recap__bilan'))).toBe(
      'No patch released in this period.',
    );
  });
});
