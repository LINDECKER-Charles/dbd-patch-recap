import { TestBed } from '@angular/core/testing';
import { provideIonicAngular } from '@ionic/angular';
import { type Observable, of, throwError } from 'rxjs';
import packageInfo from '../../../../package.json';
import { patchRef } from '../../../testing/fixtures';
import { provideTestEnvironment, textOf, useLanguage } from '../../../testing/test-providers';
import { ApiError } from '../../core/api/api-error';
import type { Meta } from '../../core/api/contract';
import { MetaService } from '../../core/data/meta-service';
import type { Loaded } from '../../core/data/network-first';
import { NBSP } from '../../core/format/format';
import { Preferences } from '../../core/preferences/preferences';
import { OfflineCache } from '../../core/storage/offline-cache';
import { CLOCK } from '../../core/time/clock';
import { RecentSearches } from '../recherche/recent-searches';
import { APP_VERSION, ReglagesPage } from './reglages.page';

const LEGAL =
  'Application non officielle, sans lien avec Behaviour Interactive. Dead by Daylight et ses visuels appartiennent à Behaviour Interactive Inc.';

const META: Meta = {
  apiVersion: '1.4.0',
  latestLive: patchRef(),
  coverage: { floorVersion: '6.0.1', floorDate: '2022-06-01', gaps: ['9.3.1'] },
  lastIngestion: { at: '2026-12-01T18:03:30Z', status: 'ok' },
  mediaEnabled: false,
};

function loaded(meta: Meta): Loaded<Meta> {
  return { data: meta, origin: 'network', savedAt: '', offline: false, error: null };
}

async function renderPage(
  load: () => Observable<Loaded<Meta>> = () => of(loaded(META)),
  now: Date = new Date(2026, 11, 8, 12),
) {
  TestBed.configureTestingModule({
    providers: [
      ...provideTestEnvironment(),
      provideIonicAngular({ mode: 'md' }),
      { provide: MetaService, useValue: { load } },
      { provide: CLOCK, useValue: () => now },
    ],
  });
  useLanguage('fr');
  const fixture = TestBed.createComponent(ReglagesPage);
  await fixture.whenStable();
  return { fixture, root: fixture.nativeElement as HTMLElement, page: fixture.componentInstance };
}

const buttonByText = (root: HTMLElement, text: string) =>
  [...root.querySelectorAll('button')].find((button) => textOf(button) === text) as
    HTMLButtonElement | undefined;

describe('ReglagesPage', () => {
  it('pose un seul h1, la mention légale exacte et la version', async () => {
    const { root } = await renderPage();

    expect(root.querySelectorAll('h1')).toHaveLength(1);
    expect(textOf(root.querySelector('h1'))).toBe('Réglages');
    expect(textOf(root.querySelector('.app-mention'))).toBe(LEGAL);
    expect(textOf(root)).toContain(`Version ${APP_VERSION}`);
    expect(APP_VERSION).toBe(packageInfo.version);
  });

  it('montre la fraîcheur et la couverture des données', async () => {
    const { root } = await renderPage();
    const infos = [...root.querySelectorAll('.app-reglage__infos li')].map((li) => textOf(li));

    expect(infos).toEqual([
      'API 1.4.0',
      `Données mises à jour le 1${NBSP}déc.${NBSP}2026`,
      `Notes complètes depuis la version 6.0.1 (1${NBSP}juin${NBSP}2022)`,
      `Versions manquantes${NBSP}: 9.3.1`,
    ]);
    const steam = root.querySelector('a.pr-source') as HTMLAnchorElement;
    expect(steam.href).toBe('https://store.steampowered.com/news/app/381210');
    expect(steam.rel).toBe('noopener noreferrer');
  });

  it('garde la mention légale quand la méta est indisponible', async () => {
    const { root } = await renderPage(() =>
      throwError(() => new ApiError({ status: 0, code: 'network-unavailable', message: 'x' })),
    );

    expect(textOf(root)).toContain('Informations sur les données indisponibles.');
    expect(textOf(root.querySelector('.app-mention'))).toBe(LEGAL);
  });

  it('change la langue de l’interface', async () => {
    const { root, fixture } = await renderPage();
    const english = root.querySelector('[role="radio"][lang="en"]') as HTMLButtonElement;

    english.click();
    await fixture.whenStable();

    expect(TestBed.inject(Preferences).current().language).toBe('en');
    expect(textOf(root.querySelector('h1'))).toBe('Settings');
    expect(textOf(root.querySelector('.app-mention'))).toBe(
      'Unofficial app, not affiliated with Behaviour Interactive. Dead by Daylight and its visuals belong to Behaviour Interactive Inc.',
    );
  });

  it('enregistre, refuse une date future et oublie la dernière partie', async () => {
    const { root, fixture } = await renderPage();
    const preferences = TestBed.inject(Preferences);
    const input = root.querySelector('input[type="date"]') as HTMLInputElement;

    expect(input.max).toBe('2026-12-08');
    input.value = '2026-09-15';
    input.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    expect(preferences.current().lastPlayed).toBe('2026-09-15');
    expect(textOf(root.querySelector('.app-reglage__valeur'))).toBe(`15${NBSP}sept.${NBSP}2026`);

    input.value = '2027-01-01';
    input.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    expect(preferences.current().lastPlayed).toBe('2026-09-15');
    expect(input.value).toBe('2026-09-15');

    buttonByText(root, 'Oublier')?.click();
    await fixture.whenStable();
    expect(preferences.current().lastPlayed).toBeNull();
    expect(textOf(root)).toContain('Aucune date enregistrée.');
  });

  it('borne la dernière partie au jour UTC, comme le récap et l’API', async () => {
    // 23 h 30 UTC : le jour local est déjà le lendemain à l'est de l'UTC (France : 0 h 30).
    const { root, fixture } = await renderPage(undefined, new Date('2026-12-08T23:30:00Z'));
    const preferences = TestBed.inject(Preferences);
    const input = root.querySelector('input[type="date"]') as HTMLInputElement;

    expect(input.max).toBe('2026-12-08');
    input.value = '2026-12-09';
    input.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    expect(preferences.current().lastPlayed).toBeNull();
  });

  it('règle le rôle et les PTB par défaut', async () => {
    const { root, fixture } = await renderPage();
    const preferences = TestBed.inject(Preferences);
    const killers = [...root.querySelectorAll('[role="radio"]')].find(
      (radio) => textOf(radio) === 'Tueurs',
    ) as HTMLButtonElement;
    const ptb = root.querySelector('input[type="checkbox"]') as HTMLInputElement;

    killers.click();
    ptb.click();
    await fixture.whenStable();

    expect(preferences.current().preferredRole).toBe('killer');
    expect(preferences.current().showPtb).toBe(true);
  });

  it('vide les données enregistrées après confirmation', async () => {
    const { root, fixture, page } = await renderPage();
    const cache = TestBed.inject(OfflineCache);
    await cache.set('meta', 'current', META);
    TestBed.inject(RecentSearches).add('trap');

    buttonByText(root, 'Vider les données enregistrées')?.click();
    await fixture.whenStable();
    expect(page['confirmOpen']()).toBe(true);

    await page['confirmClear']();
    await fixture.whenStable();

    expect(page['confirmOpen']()).toBe(false);
    expect(await cache.get('meta', 'current')).toBeUndefined();
    expect(TestBed.inject(RecentSearches).items()).toEqual([]);
    expect(textOf(root.querySelector('[role="status"]'))).toBe('Données enregistrées supprimées.');
  });
});
