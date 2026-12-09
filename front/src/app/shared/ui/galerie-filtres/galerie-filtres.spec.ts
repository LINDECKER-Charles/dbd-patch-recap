import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { NBSP } from '../../../core/format/format';
import { Viewport } from '../../../core/layout/viewport';
import type { Language } from '../../../core/preferences/preferences';
import { elementRef, itemOwnedAddon } from '../../../../testing/fixtures';
import { render, textOf } from '../../../../testing/test-providers';
import {
  type FacetRow,
  FilterGallery,
  GALLERY_COLLAPSED,
  GALLERY_COLUMNS,
  type SelectedElement,
} from './galerie-filtres';

const TRAPPER = elementRef({
  key: 'killer:the-trapper',
  kind: 'killer',
  slug: 'the-trapper',
  name: 'The Trapper',
  nameFr: null,
  role: 'killer',
  owner: null,
});
const SPRINT_BURST = elementRef();

const ROWS: readonly FacetRow[] = [
  { kind: 'killer', facets: [{ element: TRAPPER, changes: 2, bugfixes: 1 }] },
  { kind: 'perk', facets: [{ element: SPRINT_BURST, changes: 0, bugfixes: 3 }] },
];

/** Rangée de `count` compétences fictives ; les `fixOnly` premières n'ont que des correctifs. */
function perkRow(count: number, fixOnly = 0): FacetRow {
  return {
    kind: 'perk',
    facets: Array.from({ length: count }, (_, index) => ({
      element: elementRef({
        key: `perk:p-${index}`,
        slug: `p-${index}`,
        name: `Perk ${index}`,
        nameFr: null,
      }),
      changes: index < fixOnly ? 0 : 1,
      bugfixes: index < fixOnly ? 1 : 0,
    })),
  };
}

const chosen = (element: ReturnType<typeof elementRef>): SelectedElement => ({
  key: element.key,
  element,
  kind: element.kind,
  label: element.name,
});

async function renderGallery(
  rows: readonly FacetRow[],
  selection: readonly SelectedElement[] = [],
  { wide = false, language = 'fr' }: { wide?: boolean; language?: Language } = {},
) {
  TestBed.configureTestingModule({
    providers: [{ provide: Viewport, useValue: { wide: signal(wide) } }],
  });
  const fixture = await render(FilterGallery, { rows, selection }, language);
  const toggled: string[] = [];
  let cleared = 0;
  fixture.componentInstance.toggled.subscribe((key) => toggled.push(key));
  fixture.componentInstance.cleared.subscribe(() => cleared++);
  return {
    fixture,
    root: fixture.nativeElement as HTMLElement,
    toggled,
    cleared: () => cleared,
  };
}

const tiles = (root: HTMLElement) => [
  ...root.querySelectorAll<HTMLButtonElement>('.pr-galerie__entree'),
];
/** Texte lu par un lecteur d'écran : sans les nœuds `aria-hidden`. */
function spoken(element: Element): string {
  const copy = element.cloneNode(true) as Element;
  copy.querySelectorAll('[aria-hidden="true"]').forEach((node) => node.remove());
  return textOf(copy).replace(/ ,/g, ',');
}

const chips = (root: HTMLElement) => [
  ...root.querySelectorAll<HTMLButtonElement>('.pr-galerie__puce'),
];

describe('FilterGallery', () => {
  it('une rangée par type, groupe étiqueté par son type et son nombre d’éléments', async () => {
    const { root } = await renderGallery(ROWS);
    const groups = [...root.querySelectorAll('.pr-galerie__entrees[role="group"]')];

    expect(
      groups.map((group) =>
        textOf(root.querySelector(`#${group.getAttribute('aria-labelledby')}`)),
      ),
    ).toEqual(['Tueurs 1', 'Compétences 1 avec correctifs seuls']);
    const gallery = root.querySelector('.pr-galerie') as HTMLElement;
    expect(textOf(root.querySelector(`#${gallery.getAttribute('aria-labelledby')}`))).toBe(
      'Filtrer par',
    );
  });

  it('chaque entrée : bascule nommée « Filtrer sur », nom anglais, comptes dits', async () => {
    const { root } = await renderGallery(ROWS, [chosen(TRAPPER)]);
    const [trapper, sprint] = tiles(root);

    expect(spoken(trapper)).toBe(`Filtrer sur${NBSP}The Trapper, 2 changements, 1 correctif`);
    expect(trapper.getAttribute('aria-pressed')).toBe('true');
    expect(sprint.getAttribute('aria-pressed')).toBe('false');
    expect(trapper.querySelector('.pr-galerie__nom')?.getAttribute('lang')).toBe('en');
    expect(trapper.querySelector('.pr-galerie__badge')?.getAttribute('aria-hidden')).toBe('true');
    // Sans changement, pas de badge ; les correctifs sont dits.
    expect(sprint.querySelector('.pr-galerie__badge')).toBeNull();
    expect(spoken(sprint)).toBe(`Filtrer sur${NBSP}Sprint Burst, 3 correctifs`);
    // Image muette : le nom est écrit, en entier dans l'infobulle quand l'ellipse le coupe.
    expect(trapper.querySelector('[aria-hidden="true"].pr-vide')).not.toBeNull();
    expect(trapper.title).toBe('The Trapper');
    // Nom français officiel en complément, dans l'infobulle seulement (tuile compacte).
    expect(sprint.title).toBe('Sprint Burst (Sprint)');
  });

  it('infobulle sans nom français en interface anglaise', async () => {
    const { root } = await renderGallery(ROWS, [], { language: 'en' });

    expect(tiles(root)[1].title).toBe('Sprint Burst');
  });

  it('un objet de survivant propriétaire d’add-ons : sa rangée, son entrée et sa puce', async () => {
    const { item, addon } = itemOwnedAddon();
    const { root } = await renderGallery(
      [
        { kind: 'addon', facets: [{ element: addon, changes: 1, bugfixes: 0 }] },
        { kind: 'item', facets: [{ element: item, changes: 0, bugfixes: 1 }] },
      ],
      [chosen(item)],
    );
    const groups = [...root.querySelectorAll('.pr-galerie__entrees[role="group"]')];

    expect(
      groups.map((group) =>
        textOf(root.querySelector(`#${group.getAttribute('aria-labelledby')}`)),
      ),
    ).toEqual(['Add-ons 1', 'Objets 1 avec correctifs seuls']);
    expect(tiles(root).map(spoken)).toEqual([
      `Filtrer sur${NBSP}Murky Reagent, 1 changement`,
      `Filtrer sur${NBSP}Fog Vial, 1 correctif`,
    ]);
    expect(tiles(root)[1].getAttribute('aria-pressed')).toBe('true');
    expect(chips(root).map(spoken)).toEqual([`Retirer${NBSP}Fog Vial`]);
  });

  it('toucher une entrée la bascule', async () => {
    const { root, toggled } = await renderGallery(ROWS);

    tiles(root)[1].click();

    expect(toggled).toEqual([SPRINT_BURST.key]);
  });

  it('rappelle la sélection en puces qui se retirent, et l’efface d’un geste', async () => {
    const { root, toggled, cleared } = await renderGallery(ROWS, [
      chosen(SPRINT_BURST),
      { key: 'killer:the-nurse', element: null, kind: 'killer', label: 'The Nurse' },
    ]);

    // Toute puce a son icône, même un élément inconnu de la période (pictogramme de sa famille).
    expect(chips(root).map((chip) => chip.querySelector('.pr-vide, .pr-icone') !== null)).toEqual([
      true,
      true,
    ]);
    expect(chips(root).map(spoken)).toEqual([
      `Retirer${NBSP}Sprint Burst`,
      `Retirer${NBSP}The Nurse`,
    ]);
    expect(root.querySelector('.pr-galerie__puces')?.getAttribute('aria-label')).toBe(
      'Éléments choisis',
    );
    chips(root)[1].click();
    expect(toggled).toEqual(['killer:the-nurse']);

    const clear = root.querySelector<HTMLButtonElement>('.pr-galerie__selection .app-effacer');
    expect(textOf(clear)).toBe(`Tout effacer${NBSP}(éléments choisis)`);
    clear?.click();
    expect(cleared()).toBe(1);
  });

  it('une puce de famille inconnue garde une icône générique', async () => {
    const { root } = await renderGallery(ROWS, [
      { key: 'inconnu:quelque-chose', element: null, kind: null, label: 'Quelque Chose' },
    ]);

    expect(chips(root)[0].querySelector('.pr-vide--generique .pr-picto')).not.toBeNull();
  });

  it('sans sélection, la zone de sélection est déjà là : une aide, ni puce ni « Tout effacer »', async () => {
    const { root } = await renderGallery(ROWS);
    const zone = root.querySelector('.pr-galerie__selection');

    expect(textOf(zone)).toBe('Choisissez un portrait ou une icône pour filtrer');
    expect(chips(root)).toEqual([]);
    expect(zone?.querySelector('button')).toBeNull();
  });

  it('un choix n’insère rien avant les rangées : la zone de sélection reste leur dernière suivante', async () => {
    const { fixture, root } = await renderGallery(ROWS);
    const gallery = root.querySelector('.pr-galerie') as HTMLElement;
    const layout = () => [...gallery.children].map((child) => child.className);
    const before = layout();

    fixture.componentRef.setInput('selection', [chosen(TRAPPER)]);
    await fixture.whenStable();

    expect(layout()).toEqual(before);
    expect(before.at(-1)).toBe('pr-galerie__selection');
    expect(before.slice(1, -1).every((name) => name === 'pr-galerie__rangee')).toBe(true);
    expect(chips(root)).toHaveLength(1);
  });

  it('une puce ajoutée fait défiler la ligne des puces jusqu’à son début, pas celles venues de l’URL', async () => {
    const { fixture, root } = await renderGallery(ROWS, [chosen(TRAPPER)]);
    const scroller = root.querySelector('.pr-galerie__defile') as HTMLElement;
    const scrollTo = vi.fn();
    scroller.scrollTo = scrollTo;
    scroller.scrollLeft = 30;
    vi.spyOn(scroller, 'getBoundingClientRect').mockReturnValue(new DOMRect(16, 0, 120, 44));
    // La nouvelle puce est rendue à 216 px du bord de l'écran.
    vi.spyOn(HTMLElement.prototype, 'getBoundingClientRect').mockReturnValue(
      new DOMRect(216, 0, 170, 44),
    );

    fixture.componentRef.setInput('selection', [chosen(TRAPPER), chosen(SPRINT_BURST)]);
    await fixture.whenStable();
    vi.restoreAllMocks();

    expect(scrollTo).toHaveBeenCalledExactlyOnceWith({ left: 30 + 200 });
    fixture.componentRef.setInput('selection', [chosen(TRAPPER)]);
    await fixture.whenStable();
    expect(scrollTo).toHaveBeenCalledTimes(1);
  });

  it('le titre du groupe est lu sans être affiché', async () => {
    const { root } = await renderGallery(ROWS);
    const title = root.querySelector('.pr-galerie > .pr-legende') as HTMLElement;

    expect(title.classList).toContain('sr-only');
    expect(root.querySelector('.pr-galerie')?.getAttribute('aria-labelledby')).toBe(title.id);
  });

  it('un toucher ne fait pas défiler la rangée, le focus clavier la ramène en vue', async () => {
    const { root } = await renderGallery([perkRow(3)]);
    const [first, second] = tiles(root);
    const scrolled = vi.fn();
    first.scrollIntoView = scrolled;
    second.scrollIntoView = scrolled;
    const visible = vi.spyOn(Element.prototype, 'matches');

    visible.mockImplementation((selector) => selector !== ':focus-visible');
    first.focus();
    expect(scrolled).not.toHaveBeenCalled();

    visible.mockImplementation((selector) => selector === ':focus-visible');
    second.focus();
    expect(scrolled).toHaveBeenCalledWith({ block: 'nearest', inline: 'nearest' });
    visible.mockRestore();
  });

  it('une puce retirée passe le focus à sa voisine, la dernière au groupe', async () => {
    const both: SelectedElement[] = [chosen(TRAPPER), chosen(SPRINT_BURST)];
    const { fixture, root } = await renderGallery(ROWS, both);

    chips(root)[1].click();
    fixture.componentRef.setInput('selection', both.slice(0, 1));
    await fixture.whenStable();
    expect(document.activeElement).toBe(chips(root)[0]);

    chips(root)[0].click();
    fixture.componentRef.setInput('selection', []);
    await fixture.whenStable();
    expect(document.activeElement).toBe(root.querySelector('.pr-galerie'));
  });

  it('mobile : toute la rangée, sur une ligne qui défile, sans repli', async () => {
    const { root } = await renderGallery([perkRow(GALLERY_COLLAPSED + 4)]);

    expect(tiles(root)).toHaveLength(GALLERY_COLLAPSED + 4);
    expect(root.querySelector('.pr-galerie__tete button')).toBeNull();
  });

  it('bureau : deux lignes, « Tout afficher » déplie sur place puis « Réduire »', async () => {
    const { fixture, root } = await renderGallery([perkRow(GALLERY_COLLAPSED + 4)], [], {
      wide: true,
    });
    const toggle = root.querySelector<HTMLButtonElement>('.pr-galerie__tete button');
    const list = root.querySelector('.pr-galerie__entrees') as HTMLElement;

    expect(tiles(root)).toHaveLength(GALLERY_COLLAPSED);
    expect(textOf(toggle)).toBe(`Tout afficher (${GALLERY_COLLAPSED + 4})`);
    expect(toggle?.getAttribute('aria-expanded')).toBe('false');
    expect(toggle?.getAttribute('aria-controls')).toBe(list.id);

    toggle?.click();
    await fixture.whenStable();

    expect(tiles(root)).toHaveLength(GALLERY_COLLAPSED + 4);
    expect(textOf(toggle)).toBe('Réduire');
    expect(toggle?.getAttribute('aria-expanded')).toBe('true');
  });

  it('bureau : pas de bouton quand la rangée tient en deux lignes', async () => {
    const { root } = await renderGallery([perkRow(GALLERY_COLLAPSED)], [], { wide: true });

    expect(tiles(root)).toHaveLength(GALLERY_COLLAPSED);
    expect(root.querySelector('.pr-galerie__tete button')).toBeNull();
  });

  it('en anglais', async () => {
    const { root } = await renderGallery([...ROWS, perkRow(3, 1)], [chosen(TRAPPER)], {
      language: 'en',
    });

    expect(textOf(root.querySelector('.pr-galerie > .pr-legende'))).toBe('Filter by');
    expect(spoken(chips(root)[0])).toBe(`Remove${NBSP}The Trapper`);
    expect(spoken(tiles(root)[0])).toBe(`Filter on${NBSP}The Trapper, 2 changes, 1 fix`);
    expect([...root.querySelectorAll('.pr-galerie__tete')].map((head) => textOf(head))).toEqual([
      'Killers 1',
      'Perks 1 with fixes only',
      'Perks 2 + 1 with fixes only',
    ]);
    expect(textOf(root.querySelector('.pr-galerie__repere'))).toBe('Fixes only');
  });

  it('changés d’abord, puis, après un repère muet, ceux qui n’ont que des correctifs', async () => {
    const { root } = await renderGallery([perkRow(4, 2)]);
    const list = root.querySelector('.pr-galerie__entrees') as HTMLElement;

    expect(tiles(root).map((tile) => tile.title)).toEqual(['Perk 2', 'Perk 3', 'Perk 0', 'Perk 1']);
    expect([...list.children].map((child) => child.className.split(' ')[0])).toEqual([
      'pr-galerie__entree',
      'pr-galerie__entree',
      'pr-galerie__repere',
      'pr-galerie__entree',
      'pr-galerie__entree',
    ]);
    expect(root.querySelector('.pr-galerie__repere')?.getAttribute('aria-hidden')).toBe('true');
    expect(tiles(root).map((tile) => tile.classList.contains('pr-galerie__entree--seuls'))).toEqual(
      [false, false, true, true],
    );
    // L'en-tête dit les deux comptes : changés, puis le complément.
    expect(textOf(root.querySelector('.pr-galerie__tete'))).toBe(
      `Compétences 2 +${NBSP}2 avec correctifs seuls`,
    );
  });

  it('bureau replié : deux lignes d’entrées, le repère n’y prend pas de case', async () => {
    const { root } = await renderGallery([perkRow(GALLERY_COLLAPSED + 4, 10)], [], {
      wide: true,
    });

    expect(tiles(root)).toHaveLength(GALLERY_COLLAPSED);
    expect(root.querySelectorAll('.pr-galerie__repere')).toHaveLength(1);
    expect(textOf(root.querySelector('.pr-galerie__tete button'))).toBe(
      `Tout afficher (${GALLERY_COLLAPSED + 4})`,
    );
  });

  it('pas de repère quand les entrées rendues ne sont que des éléments changés', async () => {
    const { root } = await renderGallery([perkRow(GALLERY_COLLAPSED + 4, 2)], [], { wide: true });

    expect(tiles(root)).toHaveLength(GALLERY_COLLAPSED);
    expect(root.querySelector('.pr-galerie__repere')).toBeNull();
  });

  it('clavier : un seul arrêt Tab par rangée, flèches, Début et Fin dedans', async () => {
    const { fixture, root } = await renderGallery([ROWS[0], perkRow(4)], [chosen(TRAPPER)]);
    const perks = tiles(root).slice(1);
    const tabbable = () => tiles(root).filter((tile) => tile.tabIndex === 0);
    const press = (target: HTMLElement, key: string, init: KeyboardEventInit = {}) => {
      const event = new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true, ...init });
      target.dispatchEvent(event);
      return event.defaultPrevented;
    };

    expect(tabbable()).toEqual([tiles(root)[0], perks[0]]);
    perks[0].focus();
    // Alt+flèche reste au navigateur (page précédente).
    expect(press(perks[0], 'ArrowRight', { altKey: true })).toBe(false);
    expect(document.activeElement).toBe(perks[0]);
    expect(press(perks[0], 'ArrowRight')).toBe(true);
    expect(document.activeElement).toBe(perks[1]);
    press(perks[1], 'End');
    expect(document.activeElement).toBe(perks[3]);
    // Au bord, la flèche ne fait rien et laisse la page réagir.
    expect(press(perks[3], 'ArrowRight')).toBe(false);
    press(perks[3], 'Home');
    expect(document.activeElement).toBe(perks[0]);
    press(perks[0], 'ArrowRight');
    await fixture.whenStable();
    // L'entrée quittée en dernier reste l'arrêt Tab de sa rangée.
    expect(tabbable()).toEqual([tiles(root)[0], perks[1]]);
    expect(perks[1].getAttribute('aria-pressed')).toBe('false');
  });

  it('bureau : haut et bas changent de ligne, une ligne valant GALLERY_COLUMNS entrées', async () => {
    const { root } = await renderGallery([perkRow(GALLERY_COLLAPSED)], [], { wide: true });
    const entries = tiles(root);

    entries[1].focus();
    entries[1].dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true }));
    expect(document.activeElement).toBe(entries[1 + GALLERY_COLUMNS]);
    entries[1 + GALLERY_COLUMNS].dispatchEvent(
      new KeyboardEvent('keydown', { key: 'ArrowUp', bubbles: true }),
    );
    expect(document.activeElement).toBe(entries[1]);
  });

  it('l’arrêt Tab d’une rangée est son entrée choisie', async () => {
    const row = perkRow(3);
    const { root } = await renderGallery([row], [chosen(row.facets[2].element)]);

    expect(tiles(root).map((tile) => tile.tabIndex)).toEqual([-1, -1, 0]);
  });

  it('projette l’action de l’écran dans la zone de sélection, après les puces', async () => {
    @Component({
      imports: [FilterGallery],
      template: `<app-galerie-filtres [rows]="rows" [selection]="selection">
        <button galerieAction type="button">Voir</button>
      </app-galerie-filtres>`,
    })
    class Host {
      readonly rows = ROWS;
      readonly selection = [chosen(TRAPPER)];
    }
    TestBed.configureTestingModule({
      providers: [{ provide: Viewport, useValue: { wide: signal(false) } }],
    });
    const fixture = await render(Host, {});
    const root = fixture.nativeElement as HTMLElement;

    const zone = root.querySelector('.pr-galerie__selection') as HTMLElement;
    expect(textOf(zone.querySelector('[galerieAction]'))).toBe('Voir');
    expect(zone.lastElementChild?.hasAttribute('galerieAction')).toBe(true);
  });
});
