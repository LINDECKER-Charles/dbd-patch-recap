import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { provideRouter, Router, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { provideIonicAngular } from '@ionic/angular';
import { type Observable, of, throwError } from 'rxjs';
import { provideTestEnvironment, textOf, useLanguage } from '../../../testing/test-providers';
import { ApiError } from '../../core/api/api-error';
import type { BugfixGroup, ElementDetail, ElementKind, Meta, Recap } from '../../core/api/contract';
import { ElementsService } from '../../core/data/elements-service';
import type { RecapQuery } from '../../core/data/interval-query';
import { MetaService } from '../../core/data/meta-service';
import type { Loaded } from '../../core/data/network-first';
import { PatchesService } from '../../core/data/patches-service';
import { RecapService } from '../../core/data/recap-service';
import { NBSP } from '../../core/format/format';
import { Preferences } from '../../core/preferences/preferences';
import type { CacheEntry } from '../../core/storage/offline-cache';
import { PeriodForm } from './period/period-form';
import { RecapPage } from './recap.page';
import { elementRef } from '../../../testing/fixtures';
import { sampleBugfixGroup, sampleRecap } from './testing/recap-fixtures';

function loaded<T>(data: T): Loaded<T> {
  return { data, origin: 'network', savedAt: '2026-12-01T18:00:00Z', offline: false, error: null };
}

const unreachable = () =>
  throwError(() => new ApiError({ status: 0, code: 'network-unavailable', message: 'offline' }));

interface Setup {
  readonly inputs?: Record<string, string>;
  readonly lastPlayed?: string;
  readonly response?: () => Observable<Loaded<Recap>>;
  readonly latest?: CacheEntry<Recap> & { id: string };
  readonly bugfixes?: () => Observable<Loaded<BugfixGroup>>;
  readonly meta?: () => Observable<Loaded<Meta>>;
  readonly preferredRole?: 'killer' | 'survivor';
  /** Fiche d'un élément (clé choisie hors facettes) ; échec par défaut. */
  readonly detail?: (kind: ElementKind, slug: string) => Observable<Loaded<ElementDetail>>;
}

const META: Meta = {
  apiVersion: '1.4.0',
  latestLive: sampleRecap().patches[0],
  coverage: { floorVersion: '6.0.1', floorDate: '2022-06-01', gaps: [] },
  lastIngestion: { at: '2026-12-01T18:03:30Z', status: 'ok' },
  mediaEnabled: false,
};

async function renderPage({
  inputs = {},
  lastPlayed,
  response,
  latest,
  bugfixes,
  meta = () => of(loaded(META)),
  preferredRole,
  detail = () => unreachable(),
}: Setup = {}) {
  const queries: RecapQuery[] = [];
  const bugfixRequests: string[] = [];
  TestBed.configureTestingModule({
    providers: [
      ...provideTestEnvironment(),
      provideIonicAngular({ mode: 'md' }),
      {
        provide: RecapService,
        useValue: {
          load: (query: RecapQuery) => {
            queries.push(query);
            return response ? response() : of(loaded(sampleRecap()));
          },
          latest: () => Promise.resolve(latest),
        },
      },
      {
        provide: PatchesService,
        useValue: {
          list: () => of(loaded(sampleRecap())),
          bugfixes: (id: string) => {
            bugfixRequests.push(id);
            return bugfixes ? bugfixes() : of(loaded(sampleBugfixGroup()));
          },
        },
      },
      { provide: MetaService, useValue: { load: meta } },
      { provide: ElementsService, useValue: { detail } },
    ],
  });
  useLanguage('fr');
  if (lastPlayed !== undefined) {
    TestBed.inject(Preferences).setLastPlayed(lastPlayed);
  }
  if (preferredRole !== undefined) {
    TestBed.inject(Preferences).setPreferredRole(preferredRole);
  }
  const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
  const fixture = TestBed.createComponent(RecapPage);
  for (const [name, value] of Object.entries(inputs)) {
    fixture.componentRef.setInput(name, value);
  }
  await fixture.whenStable();
  return {
    fixture,
    root: fixture.nativeElement as HTMLElement,
    queries,
    navigate,
    bugfixRequests,
  };
}

const texts = (root: HTMLElement, selector: string) =>
  [...root.querySelectorAll(selector)].map((element) => textOf(element));

describe('RecapPage', () => {
  it('premier lancement : invite à choisir sa dernière partie', async () => {
    const { root, queries } = await renderPage();

    expect(texts(root, 'h1')).toEqual([`Qu'avez-vous raté${NBSP}?`]);
    expect(root.querySelector('app-period-form input[type="date"]')).not.toBeNull();
    expect(queries).toEqual([]);
  });

  it('premier lancement : « Depuis le début » d’après le plancher de la méta', async () => {
    const { root } = await renderPage();

    expect(texts(root, 'app-period-form .pr-puce')).toContain('Depuis le début');
  });

  it('premier lancement hors ligne sans méta : pas de « Depuis le début »', async () => {
    const { root } = await renderPage({ meta: unreachable });

    expect(texts(root, 'app-period-form .pr-puce')).not.toContain('Depuis le début');
    expect(root.querySelector('app-period-form input[type="date"]')).not.toBeNull();
  });

  it('nomme chaque feuille (filtres, période, note d’origine) par son titre', async () => {
    const { root } = await renderPage({ lastPlayed: '2026-09-15' });
    // ion-modal reporte aria-label du nœud hôte sur son élément role="dialog" (shadow DOM).
    const names = [...root.querySelectorAll('ion-modal')].map((modal) =>
      (modal.shadowRoot?.querySelector('[role="dialog"]') ?? modal).getAttribute('aria-label'),
    );

    expect(names).toEqual(['Filtres', 'Changer la période', "Note d'origine"]);
  });

  it('relance d’office depuis la dernière partie mémorisée (F8)', async () => {
    const { root, queries } = await renderPage({ lastPlayed: '2026-09-15' });

    expect(queries).toEqual([{ from: '2026-09-15', includePtb: false }]);
    expect(root.querySelectorAll('h1')).toHaveLength(1);
    expect(textOf(root.querySelector('.pr-recap .pr-legende'))).toBe(
      'Depuis votre dernière partie',
    );
    expect(root.querySelector('.pr-recap .pr-btn--principal')).toBeNull();
  });

  it('vue état net : catégories dans l’ordre, une carte par élément, correctifs repliés', async () => {
    const { root } = await renderPage({ lastPlayed: '2026-09-15', inputs: { vue: 'net' } });

    expect(texts(root, '.pr-section__titre')).toEqual(['Tueurs', 'Compétences', 'Maps']);
    expect(texts(root, '.pr-change__nom [lang="en"]')).toEqual([
      'Bear Trap',
      'Sprint Burst',
      'Coal Tower',
    ]);
    expect(root.querySelector('.pr-change__etapes')?.getAttribute('href')).toContain(
      '/etat-net/perk/sprint-burst?debut=2026-09-15',
    );
    expect(textOf(root.querySelector('.pr-compte'))).toBe('5 changements');
    expect(texts(root, '.pr-section__compte')).toEqual([
      `2${NBSP}changements`,
      `2${NBSP}changements`,
      `1${NBSP}changement`,
      `2${NBSP}correctifs`,
      `2${NBSP}correctifs`,
    ]);

    const fold = root.querySelector('.app-repli') as HTMLButtonElement;
    expect(fold.getAttribute('aria-expanded')).toBe('false');
    expect(root.querySelector('#recap-correctifs')?.hasAttribute('hidden')).toBe(true);
  });

  it('même unité dans l’en-tête et la barre : les correctifs sont comptés à part', async () => {
    const { root } = await renderPage({ lastPlayed: '2026-09-15' });

    expect(textOf(root.querySelector('.pr-recap__bilan'))).toContain(`5${NBSP}changements`);
    expect(textOf(root.querySelector('.pr-compte'))).toBe('5 changements');
  });

  it('charge les correctifs d’un patch à son ouverture seulement (N3)', async () => {
    const { fixture, root, bugfixRequests } = await renderPage({
      lastPlayed: '2026-09-15',
      inputs: { nature: 'correctif' },
    });

    expect(root.querySelector('.app-repli')?.getAttribute('aria-expanded')).toBe('true');
    expect(textOf(root.querySelector('.pr-compte'))).toBe('0 changement');
    const group = root.querySelector<HTMLButtonElement>('app-correctifs-patch .app-repli');
    expect(textOf(group)).toContain('10.3.1');
    expect(group?.getAttribute('aria-expanded')).toBe('false');
    expect(bugfixRequests).toEqual([]);

    group?.click();
    await fixture.whenStable();

    expect(bugfixRequests).toEqual(['10.3.1']);
    expect(group?.getAttribute('aria-expanded')).toBe('true');
    expect(texts(root, 'app-correctifs-patch h4')).toEqual(['Compétences', 'Interface et confort']);
    expect(root.querySelectorAll('#recap-correctifs .pr-change')).toHaveLength(2);

    group?.click();
    group?.click();
    await fixture.whenStable();
    expect(bugfixRequests).toEqual(['10.3.1']);
  });

  it('correctifs chargés : rôle et élément s’appliquent aux blocs', async () => {
    const { fixture, root } = await renderPage({
      lastPlayed: '2026-09-15',
      inputs: { correctifs: '1', element: 'perk:sprint-burst' },
    });

    root.querySelector<HTMLButtonElement>('app-correctifs-patch .app-repli')?.click();
    await fixture.whenStable();

    expect(root.querySelectorAll('#recap-correctifs .pr-change')).toHaveLength(1);
  });

  it('correctifs indisponibles hors ligne : message et « Réessayer »', async () => {
    let calls = 0;
    const { fixture, root } = await renderPage({
      lastPlayed: '2026-09-15',
      inputs: { correctifs: '1' },
      bugfixes: () => {
        calls++;
        return calls === 1 ? unreachable() : of(loaded(sampleBugfixGroup()));
      },
    });

    root.querySelector<HTMLButtonElement>('app-correctifs-patch .app-repli')?.click();
    await fixture.whenStable();
    expect(textOf(root.querySelector('app-correctifs-patch .app-vide__titre'))).toBe(
      "Les correctifs n'ont pas pu être chargés.",
    );

    root.querySelector<HTMLButtonElement>('app-correctifs-patch .app-vide button')?.click();
    await fixture.whenStable();
    expect(root.querySelectorAll('#recap-correctifs .pr-change')).toHaveLength(2);
  });

  it('correctifs servis du cache hors ligne : le dit', async () => {
    const offline = new ApiError({ status: 0, code: 'network-unavailable', message: 'offline' });
    const { fixture, root } = await renderPage({
      lastPlayed: '2026-09-15',
      inputs: { correctifs: '1' },
      bugfixes: () =>
        of({
          ...loaded(sampleBugfixGroup()),
          origin: 'cache' as const,
          offline: true,
          savedAt: '2026-12-03T09:00:00Z',
          error: offline,
        }),
    });

    root.querySelector<HTMLButtonElement>('app-correctifs-patch .app-repli')?.click();
    await fixture.whenStable();

    expect(textOf(root.querySelector('app-correctifs-patch .app-bandeau'))).toBe(
      `Hors ligne${NBSP}: correctifs enregistrés le 3${NBSP}déc.${NBSP}2026.`,
    );
  });

  it('montre les éléments apparus en tête du nouveau contenu', async () => {
    const killer = elementRef({
      key: 'killer:the-new',
      kind: 'killer',
      slug: 'the-new',
      name: 'The New',
      nameFr: 'Le Nouveau',
      role: 'killer',
      owner: null,
    });
    const { root } = await renderPage({
      lastPlayed: '2026-09-15',
      inputs: { vue: 'net' },
      response: () => of(loaded(sampleRecap({ newElements: [killer] }))),
    });

    expect(texts(root, '.pr-section__titre')[0]).toBe('Nouveau contenu');
    expect(texts(root, '#recap-nouveautes + ul .app-nom')).toEqual(['The New']);
    expect(texts(root, '#recap-nouveautes + ul .app-nom-fr')).toEqual(['Le Nouveau']);
    expect(root.querySelector('#recap-nouveautes + ul a')?.getAttribute('href')).toBe(
      '/tabs/recap/element/killer/the-new?debut=2026-09-15',
    );
  });

  it('un élément apparu sans changement retenu reste affiché, sans compte vide', async () => {
    const map = elementRef({ key: 'map:new-map', kind: 'map', slug: 'new-map', role: null });
    const { root } = await renderPage({
      lastPlayed: '2026-09-15',
      inputs: { vue: 'net' },
      response: () => of(loaded(sampleRecap({ items: [], bugfixes: [], newElements: [map] }))),
    });

    expect(root.querySelector('.app-vide__titre')).toBeNull();
    expect(texts(root, '.pr-section__titre')).toEqual(['Nouveau contenu']);
    expect(root.querySelector('.pr-section__compte')).toBeNull();
  });

  it('signale un patch manquant au milieu de la période', async () => {
    const recap = sampleRecap();
    const { root } = await renderPage({
      lastPlayed: '2026-09-15',
      response: () =>
        of(loaded({ ...recap, coverage: { ...recap.coverage, gaps: ['10.2.5', '9.3.1'] } })),
    });

    expect(texts(root, '.app-bandeau[role="note"]')).toEqual([
      `La note de la version 10.2.5 manque${NBSP}: ses changements n'apparaissent pas.`,
    ]);
  });

  it('l’état net garde les PTB affichées dans le récap (front-02)', async () => {
    const { root } = await renderPage({
      lastPlayed: '2026-09-15',
      inputs: { ptb: '1', vue: 'net' },
    });

    expect(root.querySelector('.pr-change__etapes')?.getAttribute('href')).toBe(
      '/tabs/recap/etat-net/perk/sprint-burst?debut=2026-09-15&ptb=1',
    );
  });

  it('dit quand les filtres ne laissent rien et propose de tout effacer', async () => {
    const { root, navigate } = await renderPage({
      lastPlayed: '2026-09-15',
      inputs: { nature: 'nerf', role: 'tueur' },
    });

    expect(textOf(root.querySelector('.app-vide__titre'))).toBe(
      'Aucun changement ne correspond à ces filtres sur la période.',
    );
    expect(texts(root, '.app-effacer')).not.toContain('Tout effacer');
    (root.querySelector('.app-vide button') as HTMLButtonElement).click();

    expect(navigate).toHaveBeenLastCalledWith(
      [],
      expect.objectContaining({
        queryParams: expect.objectContaining({ role: null, nature: null, cat: null }),
      }),
    );
  });

  it('vue chronologique par défaut : un groupe par patch, dans l’ordre de sortie', async () => {
    const { root } = await renderPage({ lastPlayed: '2026-09-15' });

    expect(texts(root, '.app-patch-tete__nom')).toEqual(['Mi-chapitre', 'Doomed Course']);
    expect(root.querySelector('.app-patch-tete__nom[lang="en"]')).not.toBeNull();
    expect(root.querySelector('.pr-change__etapes')).toBeNull();
    expect(texts(root, '.pr-change__nom [lang="en"]')).toEqual([
      'Sprint Burst',
      'Coal Tower',
      'Bear Trap',
      'Sprint Burst',
    ]);
  });

  it('propose de relancer depuis la dernière partie quand la période diffère', async () => {
    const { root, navigate } = await renderPage({
      lastPlayed: '2026-08-01',
      inputs: { debut: '2026-09-15', fin: '2026-12-01' },
    });

    expect(textOf(root.querySelector('.pr-recap .pr-legende'))).toBe(
      `Du 15${NBSP}sept. au 1${NBSP}déc.${NBSP}2026`,
    );
    (root.querySelector('.pr-recap .pr-btn--principal') as HTMLButtonElement).click();
    expect(navigate).toHaveBeenLastCalledWith(
      [],
      expect.objectContaining({
        queryParams: expect.objectContaining({ debut: null, debutVersion: null, fin: null }),
      }),
    );
  });

  it('demande les PTB au serveur par la bascule', async () => {
    const { root, navigate, queries } = await renderPage({
      lastPlayed: '2026-09-15',
      inputs: { ptb: '1', etape: 'filtres' },
    });

    expect(queries.at(-1)).toEqual({ from: '2026-09-15', includePtb: true });
    const toggle = [
      ...root.querySelectorAll<HTMLButtonElement>('.app-filtres__actions button'),
    ].find((button) => textOf(button) === 'Afficher les PTB');
    expect(toggle?.getAttribute('aria-pressed')).toBe('true');
    toggle?.click();
    expect(navigate).toHaveBeenLastCalledWith(
      [],
      expect.objectContaining({ queryParams: expect.objectContaining({ ptb: '0' }) }),
    );
  });

  it('période sans changement', async () => {
    const { root } = await renderPage({
      lastPlayed: '2026-09-15',
      response: () => of(loaded(sampleRecap({ items: [], bugfixes: [] }))),
    });

    expect(textOf(root.querySelector('.app-vide__titre'))).toBe(
      `Aucun changement entre le 15${NBSP}sept. et le 1${NBSP}déc.${NBSP}2026.`,
    );
    expect(textOf(root.querySelector('.app-vide__aide'))).toBe(
      'Le prochain patch apparaîtra ici dès sa publication.',
    );
    expect(root.querySelector('.pr-role')).toBeNull();
    expect(root.querySelector('.pr-filtres')).toBeNull();
  });

  it('période close sans changement : invite à élargir la période', async () => {
    const recap = sampleRecap({ items: [], bugfixes: [] });
    const { root } = await renderPage({
      inputs: { debut: '2026-09-15', fin: '2026-10-01' },
      response: () =>
        of(
          loaded({
            ...recap,
            interval: { ...recap.interval, to: '2026-10-01', toVersion: null, toIsLatest: false },
          }),
        ),
    });

    expect(textOf(root.querySelector('.app-vide__titre'))).toContain('Aucun changement entre');
    expect(textOf(root.querySelector('.app-vide__aide'))).toBe('Élargissez la période.');
  });

  it('avertit quand la période commence avant le plancher de couverture', async () => {
    const recap = sampleRecap();
    const { root } = await renderPage({
      lastPlayed: '2020-01-01',
      response: () =>
        of(loaded({ ...recap, coverage: { ...recap.coverage, startsBeforeFloor: true } })),
    });

    expect(textOf(root.querySelector('.app-bandeau[role="note"]'))).toContain(
      `avant la version 6.0.1 (16${NBSP}août${NBSP}2022)`,
    );
  });

  it('hors ligne : sert le dernier récap enregistré avec un bandeau', async () => {
    const { root } = await renderPage({
      lastPlayed: '2026-09-15',
      response: () =>
        throwError(
          () => new ApiError({ status: 0, code: 'network-unavailable', message: 'offline' }),
        ),
      latest: { id: 'x', value: sampleRecap(), savedAt: '2026-12-03T09:00:00Z' },
    });

    expect(textOf(root.querySelector('app-bandeau-hors-ligne .app-bandeau'))).toBe(
      `Hors ligne${NBSP}: récap enregistré le 3${NBSP}déc.${NBSP}2026.`,
    );
    expect(root.querySelectorAll('.pr-change').length).toBeGreaterThan(0);
  });

  it('hors ligne, un récap d’une autre période : liens et formulaire suivent la donnée (front-13)', async () => {
    const { fixture, root } = await renderPage({
      inputs: { debut: '2025-01-01', fin: '2025-06-01', vue: 'net' },
      response: unreachable,
      latest: {
        id: '2026-09-15..latest:ptb',
        value: sampleRecap(),
        savedAt: '2026-12-03T09:00:00Z',
      },
    });

    expect(root.querySelector('.pr-change__etapes')?.getAttribute('href')).toBe(
      '/tabs/recap/etat-net/perk/sprint-burst?debut=2026-09-15&ptb=1',
    );
    // La feuille (ion-modal) ne se rend pas sous jsdom : l'état initial du formulaire est lu.
    expect(fixture.componentInstance['periodInitial']()).toEqual({
      from: '2026-09-15',
      fromVersion: null,
      to: null,
    });
  });

  it('erreur sans cache : message, « Réessayer » et un seul h1', async () => {
    let calls = 0;
    const { fixture, root } = await renderPage({
      lastPlayed: '2026-09-15',
      response: () => {
        calls++;
        return throwError(() => new ApiError({ status: 503, code: 'unexpected', message: 'ko' }));
      },
    });

    expect(textOf(root.querySelector('.app-vide__titre'))).toBe("Le récap n'a pas pu être chargé.");
    expect(texts(root, 'h1')).toEqual(['Récap']);
    (root.querySelector('.app-vide button') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(calls).toBe(2);
  });

  it('version inconnue : propose de changer la période', async () => {
    const { root } = await renderPage({
      inputs: { debutVersion: '99.0.0' },
      response: () =>
        throwError(() => new ApiError({ status: 400, code: 'unknown-version', message: 'ko' })),
    });

    expect(textOf(root.querySelector('.app-vide__titre'))).toBe("Cette version n'existe pas.");
    expect(textOf(root.querySelector('.app-vide button'))).toBe('Changer la période');
  });

  it('galerie de filtres sous le rôle : rangées par type, sans liste déroulante', async () => {
    const { root } = await renderPage({ lastPlayed: '2026-09-15', inputs: { etape: 'filtres' } });
    const step = root.querySelector('.app-recap-etape') as HTMLElement;
    const order = [...step.children].map((child) => child.tagName.toLowerCase());

    expect(order.indexOf('app-galerie-filtres')).toBe(order.indexOf('app-selecteur-role') + 1);
    expect(texts(root, '.pr-galerie__tete .pr-legende')).toEqual([
      'Tueurs 1',
      'Survivants 1',
      'Pouvoirs 1',
      'Compétences 1',
      'Maps 1',
    ]);
    expect(root.querySelector('select')).toBeNull();
    expect(root.querySelector('ion-modal app-galerie-filtres')).toBeNull();
  });

  it('le rôle actif restreint les rangées de la galerie', async () => {
    const { root } = await renderPage({
      lastPlayed: '2026-09-15',
      inputs: { role: 'tueur', etape: 'filtres' },
    });

    expect(texts(root, '.pr-galerie__tete .pr-legende')).toEqual([
      'Tueurs 1',
      'Pouvoirs 1',
      'Maps 1',
    ]);
  });

  it('toucher un portrait ajoute l’élément à l’URL (elements=…)', async () => {
    const { root, navigate } = await renderPage({
      lastPlayed: '2026-09-15',
      inputs: { elements: 'map:coal-tower', etape: 'filtres' },
    });

    root.querySelector<HTMLButtonElement>('.pr-galerie__entree')?.click();

    expect(navigate).toHaveBeenLastCalledWith(
      [],
      expect.objectContaining({
        queryParams: expect.objectContaining({
          elements: 'map:coal-tower,killer:the-trapper',
          element: null,
          // Le rôle de la vue part avec la sélection : le lien partagé montre ce que l'on voit.
          role: 'tous',
          etape: 'filtres',
        }),
      }),
    );
  });

  it('plusieurs éléments : union des cartes, filtres nommés, correctifs comptés', async () => {
    const { root } = await renderPage({
      lastPlayed: '2026-09-15',
      inputs: { elements: 'killer:the-trapper,map:coal-tower' },
    });

    // Lien profond sans étape : droit aux résultats.
    expect(root.querySelector('.app-recap-etape')).toBeNull();
    expect(texts(root, '.pr-change__nom [lang="en"]')).toEqual(['Coal Tower', 'Bear Trap']);
    expect(texts(root, '.app-recap-actifs li')).toEqual(['The Trapper', 'Coal Tower']);
    expect(textOf(root.querySelector('.pr-compte'))).toBe('3 changements');
    expect(textOf(root.querySelector('#recap-correctifs-titre'))).toContain(`1${NBSP}correctif`);
  });

  it('masque les correctifs qui ne citent aucun élément choisi', async () => {
    const { root } = await renderPage({
      lastPlayed: '2026-09-15',
      inputs: { elements: 'power:bear-trap' },
    });

    expect(texts(root, '.pr-change__nom [lang="en"]')).toEqual(['Bear Trap']);
    expect(root.querySelector('#recap-correctifs-titre')).toBeNull();
  });

  it('passer au rôle opposé retire les éléments choisis de l’autre rôle', async () => {
    const { root, navigate } = await renderPage({
      lastPlayed: '2026-09-15',
      inputs: { elements: 'killer:the-trapper,map:coal-tower', etape: 'filtres' },
    });

    (root.querySelector('.pr-role__opt--survivant') as HTMLButtonElement).click();

    expect(navigate).toHaveBeenLastCalledWith(
      [],
      expect.objectContaining({
        queryParams: expect.objectContaining({ role: 'survivant', elements: 'map:coal-tower' }),
      }),
    );
  });

  it('élément sans changement sur la période : puce gardée, vide après filtre', async () => {
    const { root, navigate } = await renderPage({
      lastPlayed: '2026-09-15',
      inputs: { elements: 'killer:the-nurse', etape: 'filtres' },
    });

    // Fiche injoignable : nom tiré du slug, jamais la clé brute.
    expect(texts(root, '.pr-galerie__puce [lang="en"]')).toEqual(['The Nurse']);
    expect(textOf(root.querySelector('.app-vide__titre'))).toBe(
      'Aucun changement ne correspond à ces filtres sur la période.',
    );
    root.querySelector<HTMLButtonElement>('.pr-galerie__selection .app-effacer')?.click();

    expect(navigate).toHaveBeenLastCalledWith(
      [],
      expect.objectContaining({ queryParams: expect.objectContaining({ elements: null }) }),
    );
  });

  it('lit encore l’ancien lien element=… et le réécrit en elements=…', async () => {
    const { root, navigate } = await renderPage({
      lastPlayed: '2026-09-15',
      inputs: { element: 'perk:sprint-burst', etape: 'filtres' },
    });

    expect(texts(root, '.pr-galerie__puce [lang="en"]')).toEqual(['Sprint Burst']);
    root.querySelector<HTMLButtonElement>('.pr-galerie__puce')?.click();

    expect(navigate).toHaveBeenLastCalledWith(
      [],
      expect.objectContaining({
        queryParams: expect.objectContaining({ elements: null, element: null }),
      }),
    );
  });

  it('mémorise le rôle choisi sur l’appareil et le reflète dans l’URL', async () => {
    const { root, navigate } = await renderPage({
      lastPlayed: '2026-09-15',
      inputs: { etape: 'filtres' },
    });

    (root.querySelector('.pr-role__opt--survivant') as HTMLButtonElement).click();

    expect(TestBed.inject(Preferences).current().preferredRole).toBe('survivor');
    expect(navigate).toHaveBeenLastCalledWith(
      [],
      expect.objectContaining({ queryParams: expect.objectContaining({ role: 'survivant' }) }),
    );
  });

  it('nomme la puce d’une clé hors période par sa fiche', async () => {
    const babysitter = elementRef({
      key: 'perk:babysitter',
      slug: 'babysitter',
      name: 'Babysitter',
    });
    const requested: string[] = [];
    const { root } = await renderPage({
      lastPlayed: '2026-09-15',
      inputs: { elements: 'perk:babysitter', etape: 'filtres' },
      detail: (kind, slug) => {
        requested.push(`${kind}:${slug}`);
        return of(loaded({ element: babysitter } as ElementDetail));
      },
    });

    expect(requested).toEqual(['perk:babysitter']);
    expect(texts(root, '.pr-galerie__puce [lang="en"]')).toEqual(['Babysitter']);
  });

  it('lien sans rôle d’un élément de l’autre rôle : la vue montre les deux rôles', async () => {
    const { fixture, root, navigate } = await renderPage({
      lastPlayed: '2026-09-15',
      preferredRole: 'survivor',
      inputs: { elements: 'killer:the-trapper' },
    });

    expect(texts(root, '.pr-change__nom [lang="en"]')).toEqual(['Bear Trap']);
    expect(texts(root, '.app-recap-actifs li')).toEqual(['The Trapper']);

    fixture.componentRef.setInput('etape', 'filtres');
    await fixture.whenStable();
    expect(root.querySelector('.pr-role__opt--tous')?.getAttribute('aria-checked')).toBe('true');
    expect(texts(root, '.pr-galerie__tete .pr-legende')[0]).toBe('Tueurs 1');
    expect(TestBed.inject(Preferences).current().preferredRole).toBe('survivor');
    expect(navigate).not.toHaveBeenCalled();
  });

  it('« Tout effacer » revient aux deux rôles sans toucher la préférence', async () => {
    const { root, navigate } = await renderPage({
      lastPlayed: '2026-09-15',
      preferredRole: 'killer',
      inputs: { nature: 'nerf' },
    });

    root.querySelector<HTMLButtonElement>('.app-vide button')?.click();

    expect(navigate).toHaveBeenLastCalledWith(
      [],
      expect.objectContaining({
        queryParams: expect.objectContaining({ role: 'tous', nature: null }),
      }),
    );
    expect(TestBed.inject(Preferences).current().preferredRole).toBe('killer');
  });

  it('ne propose que les natures présentes, Correctif compris s’il y a des correctifs', async () => {
    const { root } = await renderPage({ lastPlayed: '2026-09-15', inputs: { etape: 'filtres' } });
    const natures = root.querySelector('.app-recap-filtres .pr-filtres') as HTMLElement;

    expect(texts(natures, '.pr-puce')).toEqual([
      'Toutes',
      'Buff',
      'Nerf',
      'Refonte',
      'Correctif',
      'Confort',
    ]);
  });

  it('le rôle filtre aussi les correctifs repliés', async () => {
    const { root } = await renderPage({ lastPlayed: '2026-09-15', inputs: { role: 'tueur' } });

    expect(textOf(root.querySelector('#recap-correctifs-titre'))).toContain(`1${NBSP}correctif`);
  });

  it('après une sélection, « Voir les N changements » de la galerie mène aux résultats', async () => {
    const { root, navigate } = await renderPage({
      lastPlayed: '2026-09-15',
      inputs: { elements: 'killer:the-trapper', role: 'tueur', etape: 'filtres' },
    });
    const action = root.querySelector<HTMLButtonElement>('.pr-galerie__selection [galerieAction]');

    expect(textOf(action)).toBe('Voir les 2 changements');
    action?.click();

    expect(navigate).toHaveBeenLastCalledWith(
      [],
      expect.objectContaining({
        queryParams: expect.objectContaining({
          etape: null,
          elements: 'killer:the-trapper',
          role: 'tueur',
        }),
      }),
    );
  });

  it('sans changement retenu, le bouton compte les correctifs', async () => {
    const { root } = await renderPage({
      lastPlayed: '2026-09-15',
      inputs: { elements: 'survivor:meg-thomas', nature: 'correctif', etape: 'filtres' },
    });
    const action = root.querySelector<HTMLButtonElement>('.pr-galerie__selection [galerieAction]');

    expect(textOf(action)).toBe('Voir le correctif');
  });

  it('une période choisie mène à l’étape des filtres', async () => {
    const { fixture, navigate } = await renderPage();
    const form = fixture.debugElement.query(By.directive(PeriodForm))
      .componentInstance as PeriodForm;

    form.submitted.emit({ from: '2026-09-15', remember: false });

    expect(navigate).toHaveBeenLastCalledWith(
      [],
      expect.objectContaining({
        queryParams: expect.objectContaining({ debut: '2026-09-15', etape: 'filtres' }),
      }),
    );
  });

  it('étape des filtres : « Que voulez-vous voir ? », un seul h1, aucun résultat', async () => {
    const { root, navigate } = await renderPage({
      lastPlayed: '2026-09-15',
      inputs: { etape: 'filtres', nature: 'nerf' },
    });

    expect(root.querySelectorAll('h1')).toHaveLength(1);
    expect(textOf(root.querySelector('#recap-filtres-titre'))).toBe(`Que voulez-vous voir${NBSP}?`);
    expect(root.querySelector('app-galerie-filtres')).not.toBeNull();
    expect(root.querySelector('.pr-change')).toBeNull();
    expect(root.querySelector('.app-recap-outils')).toBeNull();
    expect(root.querySelector('#recap-correctifs-titre')).toBeNull();
    // Ni relance ni bascule de vue : la seule action principale mène à la chronologie.
    expect(texts(root, '.pr-recap .pr-btn')).toEqual(['Changer la période']);
    expect(textOf(root.querySelector('.pr-compte'))).toBe('1 changement');
    expect(root.querySelector('.pr-compte')?.getAttribute('aria-live')).toBe('polite');

    const next = root.querySelector<HTMLButtonElement>(
      '.app-recap-etape__suite .pr-btn--principal',
    );
    expect(textOf(next)).toBe('Voir le changement');
    next?.click();

    expect(navigate).toHaveBeenLastCalledWith(
      [],
      expect.objectContaining({
        queryParams: expect.objectContaining({ etape: null, nature: 'nerf' }),
      }),
    );
  });

  it('étape des filtres sur une période sans changement : l’état vide, sans panneau', async () => {
    const { root } = await renderPage({
      lastPlayed: '2026-09-15',
      inputs: { etape: 'filtres' },
      response: () => of(loaded(sampleRecap({ items: [], bugfixes: [] }))),
    });

    expect(textOf(root.querySelector('.app-vide__titre'))).toContain('Aucun changement entre');
    expect(root.querySelector('.pr-role')).toBeNull();
    expect(root.querySelector('.app-recap-etape')).toBeNull();
  });

  it('étape des filtres : des filtres qui ne laissent rien le disent sur place', async () => {
    const { root } = await renderPage({
      lastPlayed: '2026-09-15',
      inputs: { etape: 'filtres', nature: 'nerf', role: 'tueur' },
    });

    expect(textOf(root.querySelector('.app-recap-etape .app-vide__titre'))).toBe(
      'Aucun changement ne correspond à ces filtres sur la période.',
    );
  });

  it('résultats : filtres actifs nommés, bouton « Filtres » qui ouvre la feuille', async () => {
    const { fixture, root } = await renderPage({
      lastPlayed: '2026-09-15',
      inputs: { elements: 'perk:sprint-burst', role: 'survivant', nature: 'nerf,buff', ptb: '1' },
    });

    expect(texts(root, '.app-recap-actifs li')).toEqual([
      'Survivants',
      'Sprint Burst',
      'Buff',
      'Nerf',
      'PTB comprises',
    ]);
    expect(textOf(root.querySelector('.app-recap-actifs li[lang="en"]'))).toBe('Sprint Burst');
    const open = root.querySelector<HTMLButtonElement>(
      '.app-recap-outils [aria-haspopup="dialog"]',
    );
    expect(textOf(open)).toBe(`Filtres 5,${NBSP}5 filtres actifs`);
    expect(texts(root, '.app-recap-outils .app-effacer')).toEqual(['Tout effacer']);
    expect(root.querySelector('app-galerie-filtres')).toBeNull();

    open?.click();
    await fixture.whenStable();
    expect(fixture.componentInstance['filtersOpen']()).toBe(true);

    // Une feuille présentée reste dans le document et piège le focus des tests suivants.
    fixture.componentInstance['filtersOpen'].set(false);
    await fixture.whenStable();
    expect(document.querySelector('ion-modal.show-modal')).toBeNull();
  });

  it('résultats filtrés par le seul rôle : nommé, compté et effaçable', async () => {
    const { root } = await renderPage({ lastPlayed: '2026-09-15', preferredRole: 'killer' });

    expect(texts(root, '.app-recap-actifs li')).toEqual(['Tueurs']);
    expect(textOf(root.querySelector('.app-pastille'))).toBe('1');
    expect(texts(root, '.app-recap-outils .app-effacer')).toEqual(['Tout effacer']);
  });

  it('résultats sans filtre : ni résumé, ni pastille, ni « Tout effacer »', async () => {
    const { root } = await renderPage({ lastPlayed: '2026-09-15' });

    expect(root.querySelector('.app-recap-actifs')).toBeNull();
    expect(root.querySelector('.app-pastille')).toBeNull();
    expect(root.querySelector('.app-recap-outils .app-effacer')).toBeNull();
    expect(textOf(root.querySelector('.app-recap-outils [aria-haspopup="dialog"]'))).toBe(
      'Filtres',
    );
  });
});

describe('RecapPage routée', () => {
  it('relit les filtres de l’URL après un clic sur une puce', async () => {
    TestBed.configureTestingModule({
      providers: [
        ...provideTestEnvironment(),
        provideRouter([{ path: 'tabs/recap', component: RecapPage }], withComponentInputBinding()),
        provideIonicAngular({ mode: 'md' }),
        { provide: RecapService, useValue: { load: () => of(loaded(sampleRecap())) } },
        {
          provide: PatchesService,
          useValue: { list: () => of(loaded(sampleRecap())), bugfixes: () => of() },
        },
        { provide: MetaService, useValue: { load: () => of(loaded(META)) } },
      ],
    });
    useLanguage('fr');
    TestBed.inject(Preferences).setLastPlayed('2026-09-15');
    const harness = await RouterTestingHarness.create('/tabs/recap?etape=filtres');
    const root = harness.routeNativeElement as HTMLElement;
    expect(textOf(root.querySelector('.pr-compte'))).toBe('5 changements');

    const nerf = [...root.querySelectorAll<HTMLButtonElement>('.pr-puce')].find(
      (chip) => textOf(chip) === 'Nerf',
    );
    nerf?.click();
    await harness.fixture.whenStable();

    expect(TestBed.inject(Router).url).toBe('/tabs/recap?nature=nerf&etape=filtres');
    expect(nerf?.getAttribute('aria-pressed')).toBe('true');

    root.querySelector<HTMLButtonElement>('.app-recap-etape__suite .pr-btn--principal')?.click();
    await harness.fixture.whenStable();

    expect(TestBed.inject(Router).url).toBe('/tabs/recap?nature=nerf');
    expect(texts(root, '.pr-change__nom [lang="en"]')).toEqual(['Sprint Burst']);
    expect(document.activeElement).toBe(root.querySelector('.pr-recap__titre'));
  });

  it('relit la sélection de la galerie dans l’URL après un toucher', async () => {
    TestBed.configureTestingModule({
      providers: [
        ...provideTestEnvironment(),
        provideRouter([{ path: 'tabs/recap', component: RecapPage }], withComponentInputBinding()),
        provideIonicAngular({ mode: 'md' }),
        { provide: RecapService, useValue: { load: () => of(loaded(sampleRecap())) } },
        {
          provide: PatchesService,
          useValue: { list: () => of(loaded(sampleRecap())), bugfixes: () => of() },
        },
        { provide: MetaService, useValue: { load: () => of(loaded(META)) } },
      ],
    });
    useLanguage('fr');
    TestBed.inject(Preferences).setLastPlayed('2026-09-15');
    const harness = await RouterTestingHarness.create('/tabs/recap?etape=filtres');
    const root = harness.routeNativeElement as HTMLElement;

    const trapper = root.querySelector<HTMLButtonElement>('.pr-galerie__entree');
    trapper?.click();
    await harness.fixture.whenStable();

    expect(TestBed.inject(Router).url).toBe(
      '/tabs/recap?role=tous&elements=killer:the-trapper&etape=filtres',
    );
    expect(textOf(root.querySelector('.pr-compte'))).toBe('2 changements');
    expect(trapper?.getAttribute('aria-pressed')).toBe('true');
    expect(texts(root, '.pr-galerie__puce [lang="en"]')).toEqual(['The Trapper']);
  });
});
