import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { provideIonicAngular } from '@ionic/angular';
import { NEVER, type Observable, of, throwError } from 'rxjs';
import { ApiError } from '../../core/api/api-error';
import type { PatchList, PatchSummary } from '../../core/api/contract';
import type { Loaded } from '../../core/data/network-first';
import { PatchesService } from '../../core/data/patches-service';
import { DOT, NBSP } from '../../core/format/format';
import { Preferences } from '../../core/preferences/preferences';
import { patchSummary } from '../../../testing/fixtures';
import { provideTestEnvironment, textOf, useLanguage } from '../../../testing/test-providers';
import { ChronologiePage } from './chronologie.page';

const PATCHES: PatchSummary[] = [
  patchSummary({ id: '10.3.1', version: '10.3.1', date: '2026-12-02', type: 'hotfix', name: null }),
  patchSummary({ id: '10.3.0', version: '10.3.0', date: '2026-11-18' }),
  patchSummary({
    id: '10.3.0-ptb',
    version: '10.3.0',
    date: '2026-10-28',
    channel: 'ptb',
    type: 'ptb',
    name: null,
  }),
  patchSummary({ id: '10.2.2', version: '10.2.2', date: '2026-10-14', type: 'bugfix', name: null }),
  patchSummary({
    id: '5.7.2',
    version: '5.7.2',
    date: '2022-05-24',
    type: 'hotfix',
    name: null,
    complete: false,
  }),
];

function loaded(data: PatchList, overrides: Partial<Loaded<PatchList>> = {}): Loaded<PatchList> {
  return {
    data,
    origin: 'network',
    savedAt: '2026-12-03T10:00:00Z',
    offline: false,
    error: null,
    ...overrides,
  };
}

describe('ChronologiePage', () => {
  let list: ReturnType<typeof vi.fn>;

  async function setup(
    response: () => Observable<Loaded<PatchList>> = () => of(loaded({ patches: PATCHES })),
    options: { lastPlayed?: string; showPtb?: boolean; pending?: boolean } = {},
  ) {
    list = vi.fn(response);
    TestBed.configureTestingModule({
      providers: [
        ...provideTestEnvironment(),
        provideIonicAngular({ mode: 'md' }),
        { provide: PatchesService, useValue: { list } },
      ],
    });
    useLanguage('fr');
    const preferences = TestBed.inject(Preferences);
    if (options.lastPlayed) {
      preferences.setLastPlayed(options.lastPlayed);
    }
    if (options.showPtb) {
      preferences.setShowPtb(true);
    }
    const fixture = TestBed.createComponent(ChronologiePage);
    if (options.pending) {
      // Une requête sans fin garde l'application instable : un seul rendu suffit.
      fixture.detectChanges();
    } else {
      await fixture.whenStable();
    }
    const root = fixture.nativeElement as HTMLElement;
    return { fixture, root };
  }

  const rows = (root: HTMLElement) =>
    [...root.querySelectorAll('li.pr-chrono__item a')].map((link) => textOf(link));
  const chip = (root: HTMLElement, label: string) =>
    [...root.querySelectorAll<HTMLButtonElement>('.pr-puce')].find(
      (button) => textOf(button) === label,
    ) as HTMLButtonElement;
  const ptbToggle = (root: HTMLElement) =>
    [...root.querySelectorAll<HTMLButtonElement>('.pr-btn')].find(
      (button) => textOf(button) === 'Afficher les PTB',
    ) as HTMLButtonElement;
  const settle = async (fixture: { whenStable(): Promise<unknown> }) => {
    await new Promise((resolve) => setTimeout(resolve, 350));
    await fixture.whenStable();
  };

  it('charge tous les patchs une fois et masque les PTB par défaut', async () => {
    const { root } = await setup();

    expect(list).toHaveBeenCalledExactlyOnceWith(true);
    expect(root.querySelectorAll('h1')).toHaveLength(1);
    expect(textOf(root.querySelector('h1'))).toBe('Chronologie');
    expect(rows(root)).toEqual(['Correctifs', 'Doomed Course', 'Correctifs', 'Correctifs']);
    expect(textOf(root.querySelector('.pr-compte'))).toBe(`4 patchs${DOT}PTB masquées`);
    expect(root.querySelector('.pr-compte')?.getAttribute('aria-live')).toBe('polite');
    expect([...root.querySelectorAll('h2.app-mois')].map((h) => textOf(h))).toEqual([
      `décembre${NBSP}2026`,
      `novembre${NBSP}2026`,
      `octobre${NBSP}2026`,
      `mai${NBSP}2022`,
    ]);
    expect(root.querySelector('img')).toBeNull();
  });

  it('affiche les PTB à la demande et les compte', async () => {
    const { fixture, root } = await setup();

    ptbToggle(root).click();
    await settle(fixture);

    expect(ptbToggle(root).getAttribute('aria-pressed')).toBe('true');
    expect(rows(root)).toContain('Test public');
    expect(textOf(root.querySelector('.pr-compte'))).toBe('5 patchs dont 1 PTB');
    expect(TestBed.inject(Router).url).toContain('ptb=1');
  });

  it('part de la préférence PTB de l’appareil', async () => {
    const { root } = await setup(undefined, { showPtb: true });

    expect(ptbToggle(root).getAttribute('aria-pressed')).toBe('true');
    expect(rows(root)).toHaveLength(5);
  });

  it('filtre par type, garde le filtre dans l’URL et l’efface', async () => {
    const { fixture, root } = await setup();

    chip(root, 'Hotfix').click();
    await settle(fixture);

    expect(rows(root)).toEqual(['Correctifs', 'Correctifs']);
    expect(chip(root, 'Toutes').getAttribute('aria-pressed')).toBe('false');
    expect(textOf(root.querySelector('.pr-compte'))).toBe(`2 patchs${DOT}PTB masquées`);
    expect(TestBed.inject(Router).url).toContain('types=hotfix');

    (root.querySelector('.app-effacer') as HTMLButtonElement).click();
    await settle(fixture);

    expect(rows(root)).toHaveLength(4);
    expect(root.querySelector('.app-effacer')).toBeNull();
  });

  it('lit les filtres de l’URL', async () => {
    const { fixture, root } = await setup();

    fixture.componentRef.setInput('types', 'chapitre');
    fixture.componentRef.setInput('ptb', '1');
    await fixture.whenStable();

    expect(rows(root)).toEqual(['Doomed Course', 'Test public']);
  });

  it('propose « Tout effacer » quand aucun patch ne correspond', async () => {
    const { fixture, root } = await setup();

    chip(root, 'Backend').click();
    await fixture.whenStable();

    expect(textOf(root.querySelector('.app-vide__titre'))).toBe(
      'Aucun patch ne correspond à ces filtres.',
    );
    (root.querySelector('.app-vide button') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(rows(root)).toHaveLength(4);
  });

  it('place le repère « Votre dernière partie » et la limite des notes complètes', async () => {
    const { root } = await setup(undefined, { lastPlayed: '2026-11-20' });
    const journal = root.querySelector('.app-journal') as HTMLElement;
    const sequence = [...journal.children].map((child) =>
      child.classList.contains('app-repere') ? textOf(child.querySelector('span')) : child.tagName,
    );

    expect(sequence).toEqual([
      'H2',
      'OL',
      'Votre dernière partie',
      'H2',
      'OL',
      'H2',
      'OL',
      'Notes incomplètes',
      'P',
      'H2',
      'OL',
    ]);
    const lastGame = journal.querySelector('.app-repere time');
    expect(textOf(lastGame)).toBe(`20${NBSP}nov.${NBSP}2026`);
    expect(lastGame?.getAttribute('datetime')).toBe('2026-11-20');
  });

  it('montre la dernière liste enregistrée hors ligne', async () => {
    const error = new ApiError({ status: 0, code: 'network-unavailable', message: 'injoignable' });
    const { root } = await setup(() =>
      of(loaded({ patches: PATCHES }, { origin: 'cache', offline: true, error })),
    );

    expect(textOf(root.querySelector('.app-bandeau'))).toBe(
      `Hors ligne${NBSP}: chronologie enregistrée le 3${NBSP}déc.${NBSP}2026.`,
    );
    expect(rows(root)).toHaveLength(4);
  });

  it('propose de réessayer après un échec', async () => {
    const failure = new ApiError({ status: 503, code: 'unexpected', message: 'indisponible' });
    const { fixture, root } = await setup(() => throwError(() => failure));

    expect(textOf(root.querySelector('.app-vide__titre'))).toBe(
      "La chronologie n'a pas pu être chargée.",
    );
    (root.querySelector('.app-vide button') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(list).toHaveBeenCalledTimes(2);
  });

  it('annonce le chargement', async () => {
    const { root } = await setup(() => NEVER, { pending: true });

    expect(textOf(root.querySelector('[role="status"]'))).toBe('Chargement de la chronologie…');
    expect(root.querySelector('.pr-chrono')).toBeNull();
  });

  it('dit quand aucun patch n’est encore publié', async () => {
    const { root } = await setup(() => of(loaded({ patches: [] })));

    expect(textOf(root.querySelector('.app-vide__titre'))).toBe(
      "Aucun patch n'a encore été publié.",
    );
    expect(root.querySelector('.pr-filtres')).toBeNull();
  });
});
