import { ApplicationInitStatus } from '@angular/core';
import { ComponentFixtureAutoDetect, TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { Router } from '@angular/router';
import { App } from './app';
import { appConfig } from './app.config';
import { APP_CONFIG } from './core/config/app-config';
import type { PatchDetail } from './core/api/contract';
import { Preferences } from './core/preferences/preferences';
import { patchSummary } from '../testing/fixtures';

/** Démarrage réel : providers de l'app, configuration d'exécution, routes et pages paresseuses. */
describe('App', () => {
  const BOOT_TIMEOUT_MS = 30_000;

  beforeEach(async () => {
    // Réponses par URL : configuration d'exécution, fiche du patch ouvert ; le reste échoue.
    const responses: Readonly<Record<string, unknown>> = {
      '/config.json': {
        apiUrl: 'https://api.test.local',
        siteUrl: 'https://site.test.local',
        environment: 'staging',
        umamiWebsiteId: '',
      },
      '/api/patches/10.3.0': {
        patch: patchSummary(),
        notes: [],
        previous: null,
        next: null,
        sections: [],
      } satisfies PatchDetail,
    };
    vi.stubGlobal(
      'fetch',
      vi.fn(async (input: RequestInfo | URL) => {
        const url = new URL(input instanceof Request ? input.url : String(input), 'http://app');
        const body = responses[url.pathname];
        return body === undefined
          ? new Response(null, { status: 503 })
          : new Response(JSON.stringify(body), { headers: { 'Content-Type': 'application/json' } });
      }),
    );
    TestBed.configureTestingModule({
      providers: [...appConfig.providers, { provide: ComponentFixtureAutoDetect, useValue: true }],
    });
    await TestBed.inject(ApplicationInitStatus).donePromise;
    TestBed.inject(Preferences).setLanguage('fr');
  });

  afterEach(() => vi.unstubAllGlobals());

  async function open(url: string): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(App);
    await TestBed.inject(Router).navigateByUrl(url);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it(
    'charge la configuration puis ouvre le récap dans les onglets',
    async () => {
      const root = await open('/');

      expect(TestBed.inject(APP_CONFIG).apiUrl).toBe('https://api.test.local');
      expect(TestBed.inject(Router).url).toBe('/tabs/recap');
      expect(root.querySelector('ion-tab-bar')).not.toBeNull();
      expect(root.querySelectorAll('app-recap-page h1')).toHaveLength(1);
      expect(TestBed.inject(Title).getTitle()).toBe('Récap — DBD Patch Recap');
    },
    BOOT_TIMEOUT_MS,
  );

  it(
    'ouvre un détail dans l’onglet d’origine, paramètres liés',
    async () => {
      const root = await open('/tabs/chronologie/patch/10.3.0');
      const page = root.querySelector('app-patch-page') as HTMLElement;

      expect(page.querySelector('h1')?.textContent?.trim()).toBe('Doomed Course');
      const back = page.querySelector('ion-back-button') as HTMLElement & { defaultHref?: string };
      expect(back.defaultHref).toBe('/tabs/chronologie');
    },
    BOOT_TIMEOUT_MS,
  );

  it(
    'renvoie une URL inconnue vers le récap',
    async () => {
      await open('/inconnu');

      expect(TestBed.inject(Router).url).toBe('/tabs/recap');
    },
    BOOT_TIMEOUT_MS,
  );
});
