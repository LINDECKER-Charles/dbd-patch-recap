import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { provideIonicAngular } from '@ionic/angular';
import { NEVER, type Observable, of, throwError } from 'rxjs';
import { ApiError } from '../../core/api/api-error';
import type { PatchDetail, PatchSection } from '../../core/api/contract';
import type { Loaded } from '../../core/data/network-first';
import { PatchesService } from '../../core/data/patches-service';
import { DOT, NBSP } from '../../core/format/format';
import {
  changeBlock,
  changeLine,
  elementRef,
  patchRef,
  patchSummary,
  sourceRef,
} from '../../../testing/fixtures';
import { provideTestEnvironment, textOf, useLanguage } from '../../../testing/test-providers';
import { PatchPage } from './patch.page';

const TRAPPER = elementRef({
  key: 'killer:the-trapper',
  kind: 'killer',
  slug: 'the-trapper',
  name: 'The Trapper',
  nameFr: null,
  role: 'killer',
  owner: null,
});

const SECTIONS: PatchSection[] = [
  {
    path: ['Perks', 'Survivor Perks'],
    role: 'change',
    category: 'perks',
    blocks: [changeBlock({ id: 'n1-1' })],
  },
  {
    path: ['Bug Fixes', 'Killers'],
    role: 'bugfix',
    category: 'killers',
    blocks: [
      changeBlock({
        id: 'n1-2',
        role: 'bugfix',
        category: 'killers',
        natures: ['fix'],
        elementPath: [],
        mentions: [TRAPPER],
        lines: [changeLine({ text: 'Fixed an issue where traps did not close.' })],
        source: sourceRef({ online: false, sectionPath: ['Bug Fixes', 'Killers'] }),
      }),
    ],
  },
  {
    path: ['Changes from PTB'],
    role: 'ptb-delta',
    category: 'perks',
    blocks: [changeBlock({ id: 'n1-3', role: 'ptb-delta' })],
  },
];

function patchDetail(overrides: Partial<PatchDetail> = {}): PatchDetail {
  return {
    patch: patchSummary({
      categories: [{ key: 'perks', count: 1 }],
      bugfixCount: 1,
      changeCount: 1,
    }),
    notes: [
      {
        id: '5123456789',
        kind: 'main',
        title: '10.3.0 | Doomed Course Patch Notes',
        url: 'https://store.steampowered.com/news/app/381210/view/5123456789',
        source: 'steam',
        publishedAt: '2026-11-18T15:00:00Z',
        archivedAt: '2026-11-18T16:02:00Z',
        online: true,
      },
      {
        id: '5123450000',
        kind: 'ptb-to-live',
        title: 'PTB to Live changes',
        url: null,
        source: 'steam',
        publishedAt: '2026-11-17T15:00:00Z',
        archivedAt: '2026-11-17T16:02:00Z',
        online: false,
      },
    ],
    previous: patchRef({ id: '10.2.2', version: '10.2.2', type: 'bugfix', name: null }),
    next: patchRef({ id: '10.3.1', version: '10.3.1', type: 'hotfix', name: null }),
    sections: SECTIONS,
    ...overrides,
  };
}

function loaded(data: PatchDetail, overrides: Partial<Loaded<PatchDetail>> = {}) {
  return {
    data,
    origin: 'network',
    savedAt: '2026-12-03T10:00:00Z',
    offline: false,
    error: null,
    ...overrides,
  } satisfies Loaded<PatchDetail>;
}

describe('PatchPage', () => {
  let detail: ReturnType<typeof vi.fn>;

  async function setup(
    response: () => Observable<Loaded<PatchDetail>> = () => of(loaded(patchDetail())),
    inputs: { patchId?: string; changement?: string } = { patchId: '10.3.0' },
  ) {
    detail = vi.fn(response);
    TestBed.configureTestingModule({
      providers: [
        ...provideTestEnvironment(),
        provideIonicAngular({ mode: 'md' }),
        { provide: PatchesService, useValue: { detail } },
      ],
    });
    useLanguage('fr');
    const fixture = TestBed.createComponent(PatchPage);
    document.body.appendChild(fixture.nativeElement);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    await fixture.whenStable();
    const root = fixture.nativeElement as HTMLElement;
    return { fixture, root };
  }

  afterEach(() => document.body.replaceChildren());

  const headings = (root: HTMLElement) => [...root.querySelectorAll('h1')].map((h1) => textOf(h1));

  const toggles = (root: HTMLElement) => [
    ...root.querySelectorAll<HTMLButtonElement>('.app-repli'),
  ];

  it('présente l’en-tête du patch avec un seul h1', async () => {
    const { root } = await setup();

    expect(detail).toHaveBeenCalledExactlyOnceWith('10.3.0');
    expect(root.querySelectorAll('h1')).toHaveLength(1);
    expect(root.querySelector('h1')?.getAttribute('lang')).toBe('en');
    expect(textOf(root.querySelector('h1'))).toBe('Doomed Course');
    expect(textOf(root.querySelector('.app-patch-entete .pr-patch'))).toBe('Chapitre');
    expect(textOf(root.querySelector('.app-patch-date .pr-version'))).toBe('10.3.0');
    expect(textOf(root.querySelector('.app-patch-date time'))).toBe(`18${NBSP}nov.${NBSP}2026`);
    expect(root.querySelector('.app-patch-date time')?.getAttribute('datetime')).toBe('2026-11-18');
    expect(textOf(root.querySelector('.app-patch-entete .app-aide'))).toBe(
      `1 changement${DOT}1 correctif${DOT}compétences`,
    );
    expect(root.querySelector('img')).toBeNull();
  });

  it('donne le focus au titre à l’ouverture', async () => {
    const { root } = await setup();

    expect(document.activeElement).toBe(root.querySelector('h1'));
  });

  it('cite les notes d’origine, PTB-to-Live en contexte', async () => {
    const { root } = await setup();
    const notes = [...root.querySelectorAll('.app-patch-note')];

    expect(notes.map((note) => textOf(note.querySelector('.app-aide')))).toEqual([
      'Note principale',
      'De la PTB au live (contexte)',
    ]);
    expect(textOf(notes[0].querySelector('blockquote'))).toBe('10.3.0 | Doomed Course Patch Notes');
    expect(textOf(notes[0].querySelector('a.pr-source'))).toContain("Lire la note d'origine");
    expect(notes[1].querySelector('a.pr-source')).toBeNull();
    expect(textOf(notes[1])).toContain(`Copie archivée le 17${NBSP}nov.${NBSP}2026`);
  });

  it('ouvre les changements et replie correctifs et deltas PTB', async () => {
    const { fixture, root } = await setup();

    expect(textOf(root.querySelector('.pr-section__titre'))).toBe('Compétences');
    expect(textOf(root.querySelector('.app-patch-chemin'))).toBe('Perks › Survivor Perks');
    expect(root.querySelector('.app-patch-chemin')?.getAttribute('lang')).toBe('en');
    expect(root.querySelectorAll('article.pr-change')).toHaveLength(1);
    expect(root.querySelector('.pr-change__nom a')?.getAttribute('href')).toBe(
      '/tabs/recap/element/perk/sprint-burst',
    );
    expect(root.querySelector('article.pr-change .pr-patch')).toBeNull();
    expect(toggles(root).map((button) => textOf(button.querySelector('span')))).toEqual([
      'Correctifs',
      'Ajustements depuis la PTB',
    ]);
    expect(textOf(toggles(root)[0].querySelector('.pr-section__compte'))).toBe(`1${NBSP}correctif`);
    expect(toggles(root).map((button) => button.getAttribute('aria-expanded'))).toEqual([
      'false',
      'false',
    ]);

    toggles(root)[0].click();
    await fixture.whenStable();

    const controlled = root.querySelector(`#${toggles(root)[0].getAttribute('aria-controls')}`);
    expect(toggles(root)[0].getAttribute('aria-expanded')).toBe('true');
    expect(controlled?.querySelector('article.pr-change')).not.toBeNull();
    const cited = controlled?.querySelector('.app-ancre > .app-aide a') as HTMLAnchorElement;
    expect(textOf(cited)).toBe('The Trapper');
    expect(cited.getAttribute('href')).toBe('/tabs/recap/element/killer/the-trapper');
  });

  it('rend un bloc meta d’une section de changements comme une note, hors comptes', async () => {
    const [first, ...others] = SECTIONS;
    const note = changeBlock({
      id: 'n1-meta',
      role: 'meta',
      natures: [],
      lines: [changeLine({ text: 'NOTE: Not all Killers have changed.' })],
    });
    const sections = [{ ...first, blocks: [...first.blocks, note] }, ...others];
    const { root } = await setup(() => of(loaded(patchDetail({ sections }))));

    expect(root.querySelectorAll('article.pr-change')).toHaveLength(1);
    expect(textOf(root.querySelector('.pr-section__compte'))).toBe(`1${NBSP}changement`);
    const noteLines = root.querySelector('.app-ancre > app-lignes-note');
    expect(textOf(noteLines)).toBe('NOTE: Not all Killers have changed.');
    expect(noteLines?.closest('.app-ancre')?.querySelector('.pr-badge, .pr-change')).toBeNull();
  });

  it('une section qui ne porte qu’une note s’affiche sous la catégorie qu’elle introduit', async () => {
    const [perks, ...others] = SECTIONS;
    const intro: PatchSection = {
      path: ['Content Updates'],
      role: 'change',
      category: 'other',
      blocks: [changeBlock({ id: 'intro', role: 'meta', natures: [] })],
    };
    const child = { ...perks, path: ['Content Updates', 'Survivor Perk Updates'] };
    const { root } = await setup(() =>
      of(loaded(patchDetail({ sections: [intro, child, ...others] }))),
    );

    const titles = [...root.querySelectorAll('.pr-section__titre')].map((node) => textOf(node));
    expect(titles).not.toContain('Autres changements');
    expect(textOf(root.querySelector('.pr-section__compte'))).toBe(`1${NBSP}changement`);
    expect(root.querySelector('.app-categorie app-lignes-note')).not.toBeNull();
  });

  it('une note sans section à introduire n’a ni titre de catégorie ni compte à zéro', async () => {
    const intro: PatchSection = {
      path: ['Introduction'],
      role: 'change',
      category: 'other',
      blocks: [changeBlock({ id: 'intro', role: 'meta', natures: [] })],
    };
    const { root } = await setup(() => of(loaded(patchDetail({ sections: [intro, ...SECTIONS] }))));

    const sections = [...root.querySelectorAll('section.app-categorie')];
    expect(sections[0].getAttribute('aria-labelledby')).toBeNull();
    expect(sections[0].querySelector('.pr-section')).toBeNull();
    expect(textOf(root)).not.toContain(`0${NBSP}changement`);
  });

  it('montre la note archivée quand la source d’un bloc n’est plus en ligne', async () => {
    const { fixture, root } = await setup();
    toggles(root)[0].click();
    await fixture.whenStable();

    (root.querySelector('button.pr-source') as HTMLButtonElement).click();

    expect(document.activeElement?.id).toMatch(/-note-5123456789$/);
  });

  it('ouvre, fait défiler et focalise le changement visé', async () => {
    const { root } = await setup(undefined, { patchId: '10.3.0', changement: 'n1-2' });

    expect(toggles(root)[0].getAttribute('aria-expanded')).toBe('true');
    expect(document.activeElement?.id).toMatch(/-changement-n1-2$/);
    expect(document.activeElement?.getAttribute('tabindex')).toBe('-1');
  });

  it('relie les patchs voisins', async () => {
    const { root } = await setup();
    const links = [...root.querySelectorAll<HTMLAnchorElement>('nav.app-voisins a')];

    expect(links.map((link) => textOf(link))).toEqual([
      `Patch précédent${DOT}10.2.2`,
      `Patch suivant${DOT}10.3.1`,
    ]);
    expect(links.map((link) => link.getAttribute('href'))).toEqual([
      '/tabs/recap/patch/10.2.2',
      '/tabs/recap/patch/10.3.1',
    ]);
  });

  it('avertit sur une PTB et renvoie vers le live', async () => {
    const ptb = patchSummary({
      id: '10.3.0-ptb',
      channel: 'ptb',
      type: 'ptb',
      name: null,
      date: '2026-10-28',
      relatedPtbId: null,
      relatedLiveId: '10.3.0',
    });
    const { root } = await setup(() => of(loaded(patchDetail({ patch: ptb }))));

    expect(textOf(root.querySelector('h1'))).toBe('Test public');
    expect(root.querySelector('h1')?.hasAttribute('lang')).toBe(false);
    expect(textOf(root.querySelector('.app-patch-date time'))).toBe(
      `PTB du 28${NBSP}oct.${NBSP}2026`,
    );
    expect(textOf(root.querySelector('.app-bandeau'))).toBe(
      `PTB${NBSP}: version de test, pas forcément identique au live.`,
    );
    const live = root.querySelector('.app-patch-liens a') as HTMLAnchorElement;
    expect(textOf(live)).toBe('Voir la version live');
    expect(live.getAttribute('href')).toBe('/tabs/recap/patch/10.3.0');
  });

  it('signale une note incomplète', async () => {
    const { root } = await setup(() =>
      of(loaded(patchDetail({ patch: patchSummary({ complete: false }), sections: [] }))),
    );

    expect(textOf(root.querySelector('.app-bandeau'))).toContain('Note incomplète');
    expect(textOf(root)).toContain('Cette note ne contient aucun changement détaillé.');
  });

  it('dit qu’un patch n’existe pas et ramène à la chronologie', async () => {
    const missing = new ApiError({ status: 404, code: 'not-found', message: 'inconnu' });
    const { fixture, root } = await setup(() => throwError(() => missing));
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    expect(textOf(root.querySelector('.app-vide__titre'))).toBe("Ce patch n'existe pas.");
    expect(headings(root)).toEqual(['Patch']);
    (root.querySelector('.app-vide button') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(navigate).toHaveBeenCalledWith(['/tabs', 'chronologie'], { queryParams: undefined });
  });

  it('propose de réessayer après un échec', async () => {
    const failure = new ApiError({ status: 500, code: 'unexpected', message: 'panne' });
    const { fixture, root } = await setup(() => throwError(() => failure));

    expect(textOf(root.querySelector('.app-vide__titre'))).toBe("Le patch n'a pas pu être chargé.");
    expect(headings(root)).toEqual(['Patch']);
    (root.querySelector('.app-vide button') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(detail).toHaveBeenCalledTimes(2);
  });

  it('affiche le patch enregistré hors ligne', async () => {
    const error = new ApiError({ status: 0, code: 'network-unavailable', message: 'injoignable' });
    const { root } = await setup(() =>
      of(loaded(patchDetail(), { origin: 'cache', offline: true, error })),
    );

    expect(textOf(root.querySelector('.app-bandeau'))).toBe(
      `Hors ligne${NBSP}: patch enregistré le 3${NBSP}déc.${NBSP}2026.`,
    );
  });

  it('attend l’identifiant de route avant de charger', async () => {
    const { root } = await setup(() => NEVER, {});

    expect(detail).not.toHaveBeenCalled();
    expect(textOf(root.querySelector('[role="status"]'))).toBe('Chargement du patch…');
    expect(headings(root)).toEqual(['Patch']);
  });
});
