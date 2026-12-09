import { NBSP } from '../../../core/format/format';
import { render, textOf } from '../../../../testing/test-providers';
import { PICTO_PATHS } from '../picto/pictos';
import { COUNT_ANNOUNCE_DELAY_MS, FilterBar, type FilterOption } from './barre-filtres';
import { toggleFilter } from './filter-selection';

const OPTIONS: FilterOption[] = [
  { key: 'buff', label: 'Buff', picto: 'buff' },
  { key: 'nerf', label: 'Nerf', picto: 'nerf' },
  { key: 'fix', label: 'Correctif', picto: 'correctif' },
];

describe('FilterBar', () => {
  afterEach(() => vi.useRealTimers());

  function chips(root: HTMLElement): HTMLButtonElement[] {
    return [...root.querySelectorAll<HTMLButtonElement>('.pr-puce')];
  }

  it('groupe les puces sous leur légende, « Toutes » pressée par défaut', async () => {
    const fixture = await render(FilterBar, { label: 'Nature', options: OPTIONS });
    const root = fixture.nativeElement as HTMLElement;
    const group = root.querySelector('[role="group"]') as HTMLElement;

    expect(root.querySelector(`#${group.getAttribute('aria-labelledby')}`)?.textContent).toBe(
      'Nature',
    );
    expect(chips(root).map((chip) => chip.getAttribute('aria-pressed'))).toEqual([
      'true',
      'false',
      'false',
      'false',
    ]);
    expect(root.querySelector('.pr-compte')).toBeNull();
  });

  it('chaque puce, « Toutes » comprise, porte son pictogramme, muet', async () => {
    const fixture = await render(FilterBar, { label: 'Nature', options: OPTIONS });
    const root = fixture.nativeElement as HTMLElement;

    expect(
      chips(root).map((chip) => chip.querySelector('.pr-picto path')?.getAttribute('d')),
    ).toEqual([PICTO_PATHS.tout, PICTO_PATHS.buff, PICTO_PATHS.nerf, PICTO_PATHS.correctif]);
    expect(
      chips(root).map((chip) => chip.querySelector('svg')?.getAttribute('aria-hidden')),
    ).toEqual(['true', 'true', 'true', 'true']);
    expect(chips(root).map(textOf)).toEqual(['Toutes', 'Buff', 'Nerf', 'Correctif']);
  });

  it('cumule les puces et revient à « Toutes »', async () => {
    const fixture = await render(FilterBar, { label: 'Nature', options: OPTIONS });
    const root = fixture.nativeElement as HTMLElement;

    chips(root)[3].click();
    chips(root)[1].click();
    await fixture.whenStable();
    expect(fixture.componentInstance.selected()).toEqual(['buff', 'fix']);
    expect(chips(root)[0].getAttribute('aria-pressed')).toBe('false');

    chips(root)[0].click();
    await fixture.whenStable();
    expect(fixture.componentInstance.selected()).toEqual([]);
  });

  it('annonce le compte après un temps de calme', async () => {
    vi.useFakeTimers();
    const fixture = await render(FilterBar, {
      label: 'Nature',
      options: OPTIONS,
      count: 1250,
      countNoun: 'changements',
    });
    const live = fixture.nativeElement.querySelector('.pr-compte') as HTMLElement;
    expect(live.getAttribute('aria-live')).toBe('polite');
    expect(textOf(live)).toBe(`1${NBSP}250 changements`);

    fixture.componentRef.setInput('count', 12);
    fixture.detectChanges();
    expect(textOf(live)).toBe(`1${NBSP}250 changements`);

    vi.advanceTimersByTime(COUNT_ANNOUNCE_DELAY_MS);
    fixture.detectChanges();
    expect(textOf(live)).toBe('12 changements');
  });

  it('propose « Tout effacer » quand un filtre est actif', async () => {
    const fixture = await render(FilterBar, {
      label: 'Nature',
      options: OPTIONS,
      count: 3,
      clearable: true,
    });
    let cleared = 0;
    fixture.componentInstance.cleared.subscribe(() => cleared++);

    (fixture.nativeElement.querySelector('.app-effacer') as HTMLButtonElement).click();

    expect(cleared).toBe(1);
  });
});

describe('toggleFilter', () => {
  it('garde l’ordre des options', () => {
    expect(toggleFilter(['fix'], 'buff', ['buff', 'nerf', 'fix'])).toEqual(['buff', 'fix']);
    expect(toggleFilter(['fix'], 'fix', ['buff', 'nerf', 'fix'])).toEqual([]);
  });
});
