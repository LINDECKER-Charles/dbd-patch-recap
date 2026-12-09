import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { provideIonicAngular } from '@ionic/angular';
import { NEVER, type Observable, of, throwError } from 'rxjs';
import { provideTestEnvironment, textOf, useLanguage } from '../../../testing/test-providers';
import { ApiError } from '../../core/api/api-error';
import type { ElementDetail, Recap } from '../../core/api/contract';
import { ElementsService } from '../../core/data/elements-service';
import type { Loaded } from '../../core/data/network-first';
import { NBSP } from '../../core/format/format';
import { RecapService } from '../../core/data/recap-service';
import { Preferences } from '../../core/preferences/preferences';
import { ElementPage } from './element.page';
import { changeBlock, changeLine, elementRef, itemOwnedAddon } from '../../../testing/fixtures';
import { elementDetail } from './testing/element-fixtures';
import { facetOf, sampleRecap } from '../recap/testing/recap-fixtures';

function loaded(data: ElementDetail, overrides: Partial<Loaded<ElementDetail>> = {}) {
  return {
    data,
    origin: 'network',
    savedAt: '2026-12-01T10:00:00.000Z',
    offline: false,
    error: null,
    ...overrides,
  } satisfies Loaded<ElementDetail>;
}

function loadedRecap(data: Recap): Loaded<Recap> {
  return {
    data,
    origin: 'network',
    savedAt: '2026-12-01T10:00:00.000Z',
    offline: false,
    error: null,
  };
}

async function renderPage(
  response: () => Observable<Loaded<ElementDetail>>,
  options: {
    slug?: string;
    lastPlayed?: string;
    debut?: string;
    /** Facettes du récap depuis la dernière partie ; par défaut 2 changements sur Sprint Burst. */
    facets?: Recap['facets'];
    recap?: () => Observable<Loaded<Recap>>;
  } = {},
) {
  const facets = options.facets ?? [facetOf(elementDetail().element, 2)];
  const recap = options.recap ?? (() => of(loadedRecap(sampleRecap({ facets }))));
  const load = vi.fn(recap);
  TestBed.configureTestingModule({
    providers: [
      ...provideTestEnvironment(),
      provideIonicAngular({ mode: 'md' }),
      { provide: ElementsService, useValue: { detail: response } },
      { provide: RecapService, useValue: { load } },
    ],
  });
  useLanguage('fr');
  if (options.lastPlayed) {
    TestBed.inject(Preferences).setLastPlayed(options.lastPlayed);
  }
  const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
  const fixture = TestBed.createComponent(ElementPage);
  fixture.componentRef.setInput('kind', 'perk');
  fixture.componentRef.setInput('slug', options.slug ?? 'sprint-burst');
  if (options.debut) fixture.componentRef.setInput('debut', options.debut);
  await fixture.whenStable();
  return { root: fixture.nativeElement as HTMLElement, navigate, fixture, load };
}

const headings = (root: HTMLElement) => [...root.querySelectorAll('h1')].map((h1) => textOf(h1));

describe('ElementPage', () => {
  it('relie un add-on à l’objet de survivant qui le possède', async () => {
    const { item, addon } = itemOwnedAddon();
    const { root } = await renderPage(
      () => of(loaded(elementDetail({ element: addon, owner: item }))),
      { slug: addon.slug },
    );

    expect(textOf(root.querySelector('h1'))).toBe('Murky Reagent');
    expect(textOf(root.querySelector('.app-pastille'))).toBe('Survivant');
    const owner = root.querySelector('a.app-proprio') as HTMLAnchorElement;
    expect(owner.getAttribute('href')).toBe('/tabs/recap/element/item/fog-vial');
    expect(textOf(owner)).toContain('Fog Vial');
  });

  it('rend l’en-tête, le résumé officiel et l’état actuel', async () => {
    const { root } = await renderPage(() => of(loaded(elementDetail())));
    const heading = root.querySelector('h1') as HTMLElement;

    expect(root.querySelectorAll('h1')).toHaveLength(1);
    expect(textOf(heading)).toBe('Sprint Burst');
    expect(heading.getAttribute('lang')).toBe('en');
    expect(textOf(root.querySelector('.app-nom-fr'))).toBe('Sprint');
    expect(textOf(root.querySelector('.app-pastille'))).toBe('Survivant');
    expect(textOf(root.querySelector('.app-fiche__identite .pr-legende'))).toContain('Compétence');
    const owner = root.querySelector('a.app-proprio') as HTMLAnchorElement;
    expect(owner.getAttribute('href')).toBe('/tabs/recap/element/survivor/meg-thomas');
    expect(textOf(owner)).toContain('Meg Thomas');
    expect(textOf(root)).toContain(`Disponible depuis le 14${NBSP}juin${NBSP}2016`);

    const summary = root.querySelector('.app-texte') as HTMLElement;
    expect(summary.getAttribute('lang')).toBe('fr');
    expect(textOf(root)).toContain('Résumé du site officiel');
    expect(root.querySelector('.app-etat-actuel')?.getAttribute('lang')).toBe('en');
    expect(textOf(root.querySelector('.app-etat-actuel'))).toContain('Break into a sprint');
    expect(textOf(root)).toContain('Sprint');
    expect(textOf(root.querySelector('.app-alias'))).toContain(`jusqu'au 13${NBSP}juin${NBSP}2023`);
  });

  it('donne le nom français des compétences d’un personnage', async () => {
    const { root } = await renderPage(() =>
      of(loaded(elementDetail({ children: [{ kind: 'perk', elements: [elementRef()] }] }))),
    );

    expect(textOf(root.querySelector('.app-grille-perks [lang="en"]'))).toBe('Sprint Burst');
    expect(textOf(root.querySelector('.app-grille-perks .app-nom-fr'))).toBe('Sprint');
  });

  it('liste l’historique du plus récent au plus ancien, PTB masquées par défaut', async () => {
    const { root, fixture } = await renderPage(() => of(loaded(elementDetail())));
    const versions = () =>
      [...root.querySelectorAll('.app-historique .app-histo .pr-version')]
        .map((node) => textOf(node))
        .slice(0, 4);

    expect(versions()).toEqual(['10.3.0', '10.2.0', '9.0.0', '10.1.2']);
    const toggle = [...root.querySelectorAll('button')].find(
      (button) => textOf(button) === 'Afficher les PTB (1)',
    ) as HTMLButtonElement;
    expect(toggle.getAttribute('aria-pressed')).toBe('false');

    toggle.click();
    await fixture.whenStable();

    expect(versions()).toEqual(['10.3.0', '10.3.0', '10.2.0', '9.0.0']);
    expect(toggle.getAttribute('aria-pressed')).toBe('true');
    expect(textOf(root.querySelector('.sr-only[aria-live="polite"]'))).toBe('4 patchs');
  });

  it('replie les mentions dans les correctifs', async () => {
    const { root, fixture } = await renderPage(() => of(loaded(elementDetail())));
    const toggle = root.querySelector('button.app-repli') as HTMLButtonElement;
    const list = root.querySelector(`#${toggle.getAttribute('aria-controls')}`) as HTMLElement;

    expect(toggle.getAttribute('aria-expanded')).toBe('false');
    expect(list.hidden).toBe(true);
    expect(textOf(list)).toContain('Fixed an issue where Sprint Burst');

    toggle.click();
    await fixture.whenStable();

    expect(toggle.getAttribute('aria-expanded')).toBe('true');
    expect(list.hidden).toBe(false);
  });

  it('rend une mention comme l’historique : note de développeur étiquetée', async () => {
    const base = elementDetail();
    const history = base.history.map((entry) =>
      entry.mentions.length === 0
        ? entry
        : {
            ...entry,
            mentions: entry.mentions.map((block) => ({
              ...block,
              lines: [...block.lines, changeLine({ text: 'It was unintended.', devNote: true })],
            })),
          },
    );
    const { root } = await renderPage(() => of(loaded({ ...base, history })));
    const toggle = root.querySelector('button.app-repli') as HTMLButtonElement;
    const list = root.querySelector(`#${toggle.getAttribute('aria-controls')}`) as HTMLElement;

    expect(textOf(list.querySelector('.app-note__etiquette'))).toBe('Note des développeurs');
    expect(list.querySelector('.app-note--dev')).not.toBeNull();
  });

  it('situe la dernière partie et mène à l’état net', async () => {
    const { root } = await renderPage(() => of(loaded(elementDetail())), {
      lastPlayed: '2026-09-15',
    });

    expect(textOf(root.querySelector('.pr-compte'))).toBe(
      '2 changements depuis votre dernière partie',
    );
    expect(textOf(root.querySelector('.app-repere'))).toBe('Votre dernière partie');
    expect(root.querySelectorAll('.app-histo--nouveau')).toHaveLength(2);
    const link = [...root.querySelectorAll('a.pr-btn')].find(
      (anchor) => textOf(anchor) === "Voir l'état net depuis ma dernière partie",
    );
    expect(link?.getAttribute('href')).toBe(
      '/tabs/recap/etat-net/perk/sprint-burst?debut=2026-09-15',
    );
  });

  it('mène au récap filtré sur l’élément depuis la dernière partie, avec son rôle', async () => {
    const { root } = await renderPage(() => of(loaded(elementDetail())), {
      lastPlayed: '2026-09-15',
    });
    const link = [...root.querySelectorAll('a.pr-btn')].find(
      (anchor) => textOf(anchor) === 'Voir ses changements depuis ma dernière partie',
    );

    expect(link?.getAttribute('href')).toBe(
      '/tabs/recap?elements=perk:sprint-burst&role=survivant',
    );
  });

  it('lit le récap depuis la dernière partie avec la préférence PTB', async () => {
    const { load } = await renderPage(() => of(loaded(elementDetail())), {
      lastPlayed: '2026-09-15',
    });

    expect(load).toHaveBeenCalledWith({ from: '2026-09-15', includePtb: false });
  });

  it('le compte est celui du récap que le lien ouvre, pas le nombre de patchs', async () => {
    const detail = elementDetail();
    const { root } = await renderPage(() => of(loaded(detail)), {
      lastPlayed: '2026-09-15',
      facets: [facetOf(detail.element, 11)],
    });

    expect(textOf(root.querySelector('.pr-compte'))).toBe(
      '11 changements depuis votre dernière partie',
    );
    expect(textOf(root)).toContain('Voir ses changements depuis ma dernière partie');
  });

  it('personnage sans facette (cité seulement dans le chemin d’un autre) : pas de lien', async () => {
    const detail = elementDetail();
    const dwight = {
      ...detail.element,
      key: 'survivor:dwight-fairfield',
      kind: 'survivor' as const,
      slug: 'dwight-fairfield',
      name: 'Dwight Fairfield',
      owner: null,
    };
    const { root } = await renderPage(
      () =>
        of(
          loaded({
            ...detail,
            element: dwight,
            children: [{ kind: 'perk', elements: [detail.element] }],
          }),
        ),
      { lastPlayed: '2026-12-01', facets: [facetOf(detail.element, 1)] },
    );

    expect(textOf(root)).not.toContain('Voir ses changements depuis ma dernière partie');
    expect(textOf(root)).toContain('Aucun changement depuis votre dernière partie');
    expect(root.querySelector('.pr-compte')).toBeNull();
  });

  it('un élément cité dans un bloc d’un autre, sans facette, n’ouvre pas un récap vide', async () => {
    const detail = elementDetail();
    const history = [{ ...detail.history[0], mentions: [changeBlock({ role: 'change' })] }];
    const { root } = await renderPage(() => of(loaded({ ...detail, history })), {
      lastPlayed: '2026-11-18',
      facets: [],
    });

    expect(textOf(root)).not.toContain('Voir ses changements depuis ma dernière partie');
    expect(textOf(root)).toContain('Aucun changement depuis votre dernière partie');
  });

  it('une facette qui ne porte que des correctifs suffit au lien, sans compte', async () => {
    const detail = elementDetail();
    const { root } = await renderPage(() => of(loaded(detail)), {
      lastPlayed: '2026-11-18',
      facets: [facetOf(detail.element, 0, 2)],
    });

    expect(textOf(root)).toContain('Voir ses changements depuis ma dernière partie');
    expect(textOf(root)).not.toContain('Aucun changement depuis votre dernière partie');
    expect(root.querySelector('.pr-compte')).toBeNull();
  });

  it('sans récap disponible (hors ligne, rien en cache) : ni lien ni affirmation', async () => {
    const offline = new ApiError({ status: 0, code: 'network-unavailable', message: 'offline' });
    const { root } = await renderPage(() => of(loaded(elementDetail())), {
      lastPlayed: '2026-09-15',
      recap: () => throwError(() => offline),
    });

    expect(textOf(root)).not.toContain('Voir ses changements depuis ma dernière partie');
    expect(textOf(root)).not.toContain('Aucun changement depuis votre dernière partie');
    expect(root.querySelector('.pr-compte')).toBeNull();
    expect(textOf(root)).toContain("Voir l'état net depuis ma dernière partie");
  });

  it('sur une période choisie, compte les patchs en « modifications »', async () => {
    const { root, load } = await renderPage(() => of(loaded(elementDetail())), {
      lastPlayed: '2026-12-01',
      debut: '2026-09-15',
    });

    expect(textOf(root.querySelector('.pr-compte'))).toBe('2 modifications sur la période');
    expect(load).toHaveBeenCalledTimes(1);
  });

  it('pas de lien vers le récap pour un élément hors galerie (système)', async () => {
    const detail = elementDetail();
    const system = { ...detail.element, kind: 'system' as const, role: null, owner: null };
    const { root, load } = await renderPage(() => of(loaded({ ...detail, element: system })), {
      lastPlayed: '2026-09-15',
    });

    expect(textOf(root)).not.toContain('Voir ses changements depuis ma dernière partie');
    expect(textOf(root.querySelector('.pr-compte'))).toBe(
      '2 modifications depuis votre dernière partie',
    );
    expect(load).not.toHaveBeenCalled();
  });

  it('n’affiche ni compte ni état net sans date de dernière partie', async () => {
    const { root } = await renderPage(() => of(loaded(elementDetail())));

    expect(root.querySelector('.pr-compte')).toBeNull();
    expect(root.querySelector('.app-repere')).toBeNull();
    expect(root.querySelector('a.pr-btn')).toBeNull();
  });

  it('dit qu’aucun texte complet n’est publié sans le reconstruire', async () => {
    const { root } = await renderPage(() =>
      of(
        loaded(
          elementDetail({
            currentState: null,
            currentStateGap: 'undocumented',
            documentedSince: '6.0.1',
          }),
        ),
      ),
    );

    expect(textOf(root.querySelector('.app-non-documente'))).toBe('Aucun texte complet publié');
    expect(textOf(root)).not.toContain('6.0.1');
  });

  it('dit qu’un état actuel périmé a été dépassé par des changements partiels', async () => {
    const { root } = await renderPage(() =>
      of(loaded(elementDetail({ currentState: null, currentStateGap: 'outdated' }))),
    );

    expect(textOf(root.querySelector('.app-non-documente'))).toBe(
      'Dernier texte complet dépassé par des changements partiels',
    );
  });

  it('annonce une fiche enregistrée servie hors ligne', async () => {
    const offline = new ApiError({ status: 0, code: 'network-unavailable', message: 'offline' });
    const { root } = await renderPage(() =>
      of(loaded(elementDetail(), { origin: 'cache', offline: true, error: offline })),
    );

    expect(textOf(root.querySelector('.app-bandeau'))).toBe(
      `Hors ligne${NBSP}: fiche enregistrée le 1${NBSP}déc.${NBSP}2026.`,
    );
  });

  it('remplace un ancien slug par le slug courant', async () => {
    const { navigate } = await renderPage(() => of(loaded(elementDetail())), {
      slug: 'adrenaline-rush',
    });

    expect(navigate).toHaveBeenCalledTimes(1);
    expect(navigate).toHaveBeenCalledWith(['/tabs', 'recap', 'element', 'perk', 'sprint-burst'], {
      queryParamsHandling: 'preserve',
      replaceUrl: true,
    });
  });

  it('rend un 404 avec retour à la recherche', async () => {
    const { root, navigate } = await renderPage(() =>
      throwError(() => new ApiError({ status: 404, code: 'not-found', message: 'absent' })),
    );

    expect(textOf(root.querySelector('.app-vide__titre'))).toBe('Cet élément est introuvable.');
    expect(headings(root)).toEqual(['Fiche']);
    (root.querySelector('.app-vide button') as HTMLButtonElement).click();
    expect(navigate).toHaveBeenCalledWith(['/tabs', 'recherche']);
  });

  it('distingue une fiche jamais enregistrée d’une erreur', async () => {
    const { root } = await renderPage(() =>
      throwError(
        () => new ApiError({ status: 0, code: 'network-unavailable', message: 'offline' }),
      ),
    );

    expect(textOf(root.querySelector('.app-vide__titre'))).toBe(
      "La fiche n'a pas pu être chargée.",
    );
    expect(textOf(root.querySelector('.app-vide__aide'))).toBe(
      "Cette fiche n'est pas enregistrée sur l'appareil.",
    );
    expect(headings(root)).toEqual(['Fiche']);
  });

  it('titre l’écran par la barre pendant le chargement', async () => {
    // Slug pas encore lié par le routeur : la fiche reste en chargement.
    const { root } = await renderPage(() => NEVER, { slug: '' });

    expect(textOf(root.querySelector('[role="status"]'))).toBe('Chargement de la fiche…');
    expect(headings(root)).toEqual(['Fiche']);
  });

  it('relance le chargement après une erreur', async () => {
    let calls = 0;
    const { root, fixture } = await renderPage(() => {
      calls++;
      return calls === 1
        ? throwError(() => new ApiError({ status: 503, code: 'unexpected', message: 'down' }))
        : of(loaded(elementDetail()));
    });

    expect(headings(root)).toEqual(['Fiche']);
    (root.querySelector('.app-vide button') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(calls).toBe(2);
    expect(headings(root)).toEqual(['Sprint Burst']);
  });
});
