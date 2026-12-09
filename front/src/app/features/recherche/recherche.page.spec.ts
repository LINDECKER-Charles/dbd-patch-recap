import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { provideIonicAngular } from '@ionic/angular';
import { type Observable, of, throwError } from 'rxjs';
import { changeBlock, elementRef, patchRef, sourceRef } from '../../../testing/fixtures';
import { provideTestEnvironment, textOf, useLanguage } from '../../../testing/test-providers';
import { ApiError } from '../../core/api/api-error';
import type { SearchResult } from '../../core/api/contract';
import { SearchService } from '../../core/data/search-service';
import { DOT, NBSP } from '../../core/format/format';
import { RecentSearches } from './recent-searches';
import { ELEMENTS_PREVIEW, RecherchePage } from './recherche.page';

const TRAPPER = elementRef({
  key: 'killer:the-trapper',
  kind: 'killer',
  slug: 'the-trapper',
  name: 'The Trapper',
  nameFr: 'Le Trappeur',
  role: 'killer',
  owner: null,
});

function result(overrides: Partial<SearchResult> = {}): SearchResult {
  return {
    query: 'trap',
    elements: [
      { element: TRAPPER, match: 'name', matchedAlias: null, changeCount: 3 },
      {
        element: elementRef({
          key: 'perk:hex-ruin',
          slug: 'hex-ruin',
          name: 'Hex: Ruin',
          nameFr: null,
        }),
        match: 'alias',
        matchedAlias: 'Trap Ruin',
        changeCount: 1,
      },
    ],
    changes: [
      {
        block: changeBlock({
          id: 'note-7',
          natures: ['buff'],
          source: sourceRef({ patchId: '10.4.0', version: '10.4.0' }),
        }),
        element: TRAPPER,
        snippet: 'Bear Trap: Reduced the time to set a trap.',
        highlights: [
          [5, 4],
          [37, 4],
        ],
      },
    ],
    patches: [],
    ...overrides,
  };
}

async function renderPage(
  search: (q: string, limit: number) => Observable<SearchResult>,
  q?: string,
) {
  const calls: string[] = [];
  const limits: number[] = [];
  TestBed.configureTestingModule({
    providers: [
      ...provideTestEnvironment(),
      provideIonicAngular({ mode: 'md' }),
      {
        provide: SearchService,
        useValue: {
          search: (term: string, limit = 20) => {
            calls.push(term);
            limits.push(limit);
            return search(term, limit);
          },
        },
      },
    ],
  });
  useLanguage('fr');
  const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
  const fixture = TestBed.createComponent(RecherchePage);
  if (q !== undefined) {
    fixture.componentRef.setInput('q', q);
  }
  await fixture.whenStable();
  return { fixture, root: fixture.nativeElement as HTMLElement, navigate, calls, limits };
}

describe('RecherchePage', () => {
  it('rend éléments et changements, surlignés sans HTML injecté', async () => {
    const { root } = await renderPage(() => of(result()), 'trap');
    const [trapper, ruin] = [...root.querySelectorAll('.app-resultat:not(.app-resultat--texte)')];

    expect(root.querySelectorAll('h1')).toHaveLength(1);
    expect(textOf(root.querySelector('[aria-live="polite"]'))).toBe(`2 éléments${DOT}1 changement`);
    expect(textOf(trapper.querySelector('.app-nom'))).toBe('The Trapper');
    expect(textOf(trapper.querySelector('mark'))).toBe('Trap');
    expect(trapper.getAttribute('href')).toBe('/tabs/recap/element/killer/the-trapper');
    expect(textOf(trapper.querySelector('.pr-change__type'))).toBe(`Tueur${DOT}3 changements`);

    expect(textOf(trapper.querySelector('.app-nom-fr'))).toBe('Le Trappeur');
    expect(trapper.querySelector('.app-nom-fr mark')).toBeNull();

    expect(ruin.querySelector('.app-nom mark')).toBeNull();
    expect(ruin.querySelector('.app-nom-fr')).toBeNull();
    expect(textOf(ruin.querySelector('.app-ancien-nom'))).toBe('anciennement Trap Ruin');
    expect(ruin.querySelector('.app-ancien-nom [lang="en"]')).not.toBeNull();

    const change = root.querySelector('.app-resultat--texte') as HTMLAnchorElement;
    const snippet = change.querySelector('.app-extrait') as HTMLElement;
    expect(snippet.textContent).toBe('Bear Trap: Reduced the time to set a trap.');
    expect([...snippet.querySelectorAll('mark')].map((mark) => mark.textContent)).toEqual([
      'Trap',
      'trap',
    ]);
    expect(snippet.getAttribute('lang')).toBe('en');
    expect(change.getAttribute('href')).toBe('/tabs/recap/patch/10.4.0?changement=note-7');
  });

  it.each(['fr', 'en'] as const)(
    'surligne le nom français qui a trouvé l’élément, interface en %s',
    async (language) => {
      const { root, fixture } = await renderPage(
        () =>
          of(
            result({
              query: 'trapp',
              elements: [
                {
                  element: TRAPPER,
                  match: 'french-name',
                  matchedAlias: 'Le Trappeur',
                  changeCount: 3,
                },
              ],
              changes: [],
            }),
          ),
        'trapp',
      );
      useLanguage(language);
      await fixture.whenStable();
      const hit = root.querySelector('.app-resultat') as HTMLElement;

      expect(hit.querySelector('.app-nom mark')).toBeNull();
      expect(textOf(hit.querySelector('.app-nom-fr'))).toBe('Le Trappeur');
      expect(hit.querySelector('.app-nom-fr')?.getAttribute('lang')).toBe('fr');
      expect(textOf(hit.querySelector('.app-nom-fr mark'))).toBe('Trapp');
      expect(hit.querySelector('.app-ancien-nom')).toBeNull();
    },
  );

  it('n’ajoute pas le nom français à un résultat en interface anglaise', async () => {
    const { root, fixture } = await renderPage(() => of(result()), 'trap');
    useLanguage('en');
    await fixture.whenStable();

    expect(root.querySelector('.app-nom-fr')).toBeNull();
  });

  it('liste les patchs trouvés par version ou par nom', async () => {
    const { root } = await renderPage(
      () =>
        of(
          result({
            elements: [],
            changes: [],
            patches: [patchRef({ id: '10.4.0', version: '10.4.0', name: 'Trapped' })],
          }),
        ),
      '10.4',
    );
    const link = root.querySelector('#recherche-patchs + ul a') as HTMLAnchorElement;

    expect(textOf(root.querySelector('[aria-live="polite"]'))).toBe(
      `0 élément${DOT}0 changement${DOT}1 patch`,
    );
    expect(link.getAttribute('href')).toBe('/tabs/recap/patch/10.4.0');
    expect(textOf(link.querySelector('.app-nom'))).toBe('Trapped');
  });

  it('retient une recherche aboutie sur l’appareil', async () => {
    await renderPage(() => of(result()), 'trap');

    expect(TestBed.inject(RecentSearches).items()).toEqual(['trap']);
  });

  it('dit l’absence de résultat avec le texte de la charte', async () => {
    const { root } = await renderPage(
      () => of(result({ query: 'vecna', elements: [], changes: [], patches: [] })),
      'vecna',
    );

    expect(textOf(root.querySelector('.app-vide__titre'))).toBe(
      `Aucun élément ne correspond à «${NBSP}vecna${NBSP}». Vérifiez l'orthographe ou essayez un ancien nom.`,
    );
    expect(TestBed.inject(RecentSearches).items()).toEqual([]);
  });

  it('limite les éléments puis les affiche tous sur demande', async () => {
    const many = Array.from({ length: ELEMENTS_PREVIEW + 1 }, (_, index) => ({
      element: elementRef({ key: `perk:p${index}`, slug: `p${index}`, name: `Perk ${index}` }),
      match: 'name' as const,
      matchedAlias: null,
      changeCount: 1,
    }));
    const { root, fixture } = await renderPage(
      () => of(result({ elements: many, changes: [] })),
      'perk',
    );
    const rows = () => root.querySelectorAll('#recherche-elements + ul li').length;

    expect(rows()).toBe(ELEMENTS_PREVIEW);
    const more = [...root.querySelectorAll('button')].find(
      (button) => textOf(button) === 'Afficher tous les éléments',
    ) as HTMLButtonElement;
    more.click();
    await fixture.whenStable();

    expect(rows()).toBe(ELEMENTS_PREVIEW + 1);
  });

  it('une liste au plafond n’est pas un total : « 20+ », puis « Afficher plus » relève la limite', async () => {
    const changesOf = (count: number) =>
      Array.from({ length: count }, (_, index) => ({
        ...result().changes[0],
        block: changeBlock({ id: `c-${index}` }),
      }));
    const { root, fixture, limits } = await renderPage(
      (_term, limit) => of(result({ changes: changesOf(limit === 20 ? 20 : 27) })),
      'hex',
    );
    const rows = () => root.querySelectorAll('#recherche-changements + ul li').length;
    const showMore = () =>
      [
        ...root.querySelectorAll<HTMLButtonElement>('#recherche-changements ~ * button, button'),
      ].find((button) => textOf(button) === 'Afficher plus');

    expect(textOf(root.querySelector('[aria-live="polite"]'))).toBe(
      `2 éléments${DOT}20+ changements`,
    );
    expect(textOf(root.querySelector('#recherche-changements'))).toBe(`Changements${DOT}20+`);
    expect(rows()).toBe(10);

    showMore()?.click();
    await fixture.whenStable();
    expect(rows()).toBe(20);
    expect(limits).toEqual([20]);

    showMore()?.click();
    await fixture.whenStable();
    expect(limits).toEqual([20, 50]);
    expect(rows()).toBe(27);
    expect(textOf(root.querySelector('#recherche-changements'))).toBe(`Changements${DOT}27`);
    expect(showMore()).toBeUndefined();
  });

  it('annonce qu’il faut une connexion plutôt qu’une erreur', async () => {
    const { root } = await renderPage(
      () =>
        throwError(
          () => new ApiError({ status: 0, code: 'network-unavailable', message: 'offline' }),
        ),
      'trap',
    );

    expect(textOf(root.querySelector('.app-bandeau'))).toBe(
      `Hors ligne${NBSP}: la recherche nécessite une connexion.`,
    );
    expect(root.querySelector('.app-vide')).toBeNull();
  });

  it('propose de réessayer après une erreur serveur', async () => {
    let attempt = 0;
    const { root, fixture, calls } = await renderPage(() => {
      attempt++;
      return attempt === 1
        ? throwError(() => new ApiError({ status: 503, code: 'unexpected', message: 'down' }))
        : of(result());
    }, 'trap');

    expect(textOf(root.querySelector('.app-vide__titre'))).toBe("La recherche n'a pas pu aboutir.");
    (root.querySelector('.app-vide button') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(calls).toEqual(['trap', 'trap']);
    expect(root.querySelectorAll('.app-resultat').length).toBeGreaterThan(0);
  });

  it('ne cherche pas sous deux caractères', async () => {
    const { root, calls } = await renderPage(() => of(result()), 't');

    expect(calls).toEqual([]);
    expect(textOf(root)).toContain(`Saisissez au moins 2${NBSP}caractères.`);
  });

  it('met le terme saisi dans l’URL sans entrée d’historique', async () => {
    const { root, fixture, navigate, calls } = await renderPage(() => of(result()));
    const input = root.querySelector('input[type="search"]') as HTMLInputElement;

    input.value = '  trap ';
    input.dispatchEvent(new Event('input'));
    (root.querySelector('form') as HTMLFormElement).dispatchEvent(
      new Event('submit', { cancelable: true }),
    );
    await fixture.whenStable();

    expect(calls).toEqual(['trap']);
    expect(navigate).toHaveBeenCalledWith(
      [],
      expect.objectContaining({
        queryParams: { q: 'trap' },
        queryParamsHandling: 'merge',
        replaceUrl: true,
      }),
    );
  });

  it('relance une recherche récente', async () => {
    localStorage.setItem('dbdrecap.recherche.recents.v1', JSON.stringify(['nurse']));
    const { root, fixture, calls } = await renderPage(() => of(result()));
    const recent = root.querySelector('.app-recent') as HTMLButtonElement;

    expect(textOf(recent)).toBe('nurse');
    recent.click();
    await fixture.whenStable();

    expect(calls).toEqual(['nurse']);
    expect((root.querySelector('input[type="search"]') as HTMLInputElement).value).toBe('nurse');
  });
});
