import {
  afterRenderEffect,
  ChangeDetectionStrategy,
  Component,
  computed,
  type ElementRef as DomRef,
  inject,
  input,
  output,
  signal,
  viewChild,
  viewChildren,
} from '@angular/core';
import type { ElementKind, ElementRef, RecapFacet } from '../../../core/api/contract';
import { Formatter } from '../../../core/format/formatter';
import { COMMON_I18N } from '../../../core/i18n/common.i18n';
import { injectMessages } from '../../../core/i18n/i18n';
import { Labels } from '../../../core/labels/labels';
import { Viewport } from '../../../core/layout/viewport';
import { Glyph } from '../icone/icone';
import { ElementIcon } from '../icone-element/icone-element';
import { Picto } from '../picto/picto';
import { GALERIE_I18N } from './galerie-filtres.i18n';

/** Une rangée : les éléments filtrables d'un type, dans l'ordre d'affichage. */
export interface FacetRow {
  readonly kind: ElementKind;
  readonly facets: readonly RecapFacet[];
}

/** Un élément choisi ; `element` est null pour une clé inconnue des rangées. */
export interface SelectedElement {
  readonly key: string;
  readonly element: ElementRef | null;
  /** Famille de la puce : celle de l'élément, à défaut celle de la clé ; null si elle est inconnue. */
  readonly kind: ElementKind | null;
  /** Nom de la puce : celui de l'élément, à défaut un nom lisible tiré de la clé. */
  readonly label: string;
}

/** Une rangée telle qu'affichée : changés d'abord, puis ceux qui n'ont que des correctifs. */
interface RowView {
  readonly row: FacetRow;
  readonly id: string;
  /** Entrées rendues, dans l'ordre (repliée sur bureau : les premières seulement). */
  readonly facets: readonly RecapFacet[];
  readonly changed: number;
  readonly fixOnly: number;
  /** Index de la première entrée « correctifs seuls » précédée du repère, sinon -1. */
  readonly boundary: number;
  readonly total: number;
  readonly foldable: boolean;
  readonly expanded: boolean;
  /** Seule entrée de la rangée atteinte par Tab (tabindex itinérant). */
  readonly tabStop: string | null;
}

/**
 * Colonnes d'une rangée sur bureau : la colonne de lecture (720 px) est fixe à partir de 1024 px,
 * la grille aussi (charte, `.pr-galerie__entrees` : 10 tuiles compactes de 64 px au moins).
 * Repliée, une rangée montre deux lignes ; le repère « Correctifs seuls » n'y prend pas de case
 * (filet sur la première entrée qui le suit).
 */
export const GALLERY_COLUMNS = 10;
export const GALLERY_COLLAPSED = 2 * GALLERY_COLUMNS;

/** Touches de déplacement dans une rangée : décalage d'index, ou bornes. */
const MOVES: Readonly<Record<string, (index: number, last: number, wide: boolean) => number>> = {
  ArrowRight: (index) => index + 1,
  ArrowLeft: (index) => index - 1,
  ArrowDown: (index, _last, wide) => (wide ? index + GALLERY_COLUMNS : index),
  ArrowUp: (index, _last, wide) => (wide ? index - GALLERY_COLUMNS : index),
  Home: () => 0,
  End: (_index, last) => last,
};

let nextId = 0;

/**
 * Galerie de filtres : portraits et icônes des éléments, rangés par type, chacun un bouton à
 * bascule (`aria-pressed`). Dans une rangée, les éléments changés d'abord, puis, après un repère,
 * ceux qui n'ont que des correctifs. Sous les rangées, une zone de sélection de hauteur fixe,
 * présente dès le premier rendu et collée au bas de l'écran tant que la galerie défile : une aide
 * d'attente, puis les puces (une ligne qui défile) et l'action que l'écran y projette
 * (`[galerieAction]`). Choisir ne décale donc jamais une tuile. Clavier : un seul arrêt Tab par
 * rangée, flèches, Début et Fin dedans. Tuiles compactes partout ; moins de 1024 px, une ligne qui
 * défile par rangée ; bureau, deux lignes, « Tout afficher » déplie sur place.
 */
@Component({
  selector: 'app-galerie-filtres',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ElementIcon, Glyph, Picto],
  host: { class: 'app-contents' },
  templateUrl: './galerie-filtres.html',
})
export class FilterGallery {
  protected readonly m = injectMessages(COMMON_I18N);
  protected readonly g = injectMessages(GALERIE_I18N);
  protected readonly labels = inject(Labels);
  protected readonly format = inject(Formatter);
  private readonly wide = inject(Viewport).wide;
  protected readonly uid = `app-galerie-${++nextId}`;

  readonly rows = input.required<readonly FacetRow[]>();
  readonly selection = input.required<readonly SelectedElement[]>();

  /** Bascule d'un élément (galerie) ou retrait (puce). */
  readonly toggled = output<string>();
  readonly cleared = output<void>();

  private readonly expanded = signal<ReadonlySet<ElementKind>>(new Set());
  /** Dernière entrée focalisée de chaque rangée : Tab y revient. */
  private readonly lastFocused = signal<ReadonlyMap<ElementKind, string>>(new Map());
  private readonly group = viewChild.required<DomRef<HTMLElement>>('group');
  private readonly chips = viewChildren<DomRef<HTMLButtonElement>>('chip');
  private readonly chipScroller = viewChild<DomRef<HTMLElement>>('defile');
  /** Puces au rendu précédent ; null avant le premier : une sélection venue de l'URL ne défile pas. */
  private renderedChips: number | null = null;
  /** Puce retirée au clavier : le focus passe à sa voisine, sinon au groupe. */
  private pendingFocus: { readonly index: number; readonly before: number } | null = null;

  protected readonly selectedKeys = computed(
    () => new Set(this.selection().map((chosen) => chosen.key)),
  );

  protected readonly views = computed<readonly RowView[]>(() =>
    this.rows().map((row) => {
      const changed = row.facets.filter((facet) => facet.changes > 0);
      const fixOnly = row.facets.filter((facet) => facet.changes === 0);
      const ordered = [...changed, ...fixOnly];
      const foldable = this.wide() && ordered.length > GALLERY_COLLAPSED;
      const expanded = foldable && this.expanded().has(row.kind);
      const facets = foldable && !expanded ? ordered.slice(0, GALLERY_COLLAPSED) : ordered;
      // Repère entre les deux groupes, s'il en reste un de chaque côté parmi les entrées rendues.
      const marked = changed.length > 0 && changed.length < facets.length;
      return {
        row,
        id: `${this.uid}-${row.kind}`,
        facets,
        changed: changed.length,
        fixOnly: fixOnly.length,
        boundary: marked ? changed.length : -1,
        total: ordered.length,
        foldable,
        expanded,
        tabStop: this.tabStop(row.kind, facets),
      };
    }),
  );

  constructor() {
    // Une puce ajoutée arrive en fin de ligne : la ligne défile jusqu'à son début, sans toucher au
    // défilement de la page (pas de scrollIntoView).
    afterRenderEffect(() => {
      const count = this.selection().length;
      const scroller = this.chipScroller()?.nativeElement;
      const added = this.chips().at(-1)?.nativeElement;
      if (this.renderedChips !== null && count > this.renderedChips && scroller && added) {
        const offset = added.getBoundingClientRect().left - scroller.getBoundingClientRect().left;
        scroller.scrollTo?.({ left: scroller.scrollLeft + offset });
      }
      this.renderedChips = count;
    });
    afterRenderEffect(() => {
      const count = this.selection().length;
      const chips = this.chips();
      const pending = this.pendingFocus;
      if (pending === null || count >= pending.before) {
        return;
      }
      this.pendingFocus = null;
      const neighbour = chips[Math.min(pending.index, chips.length - 1)];
      (neighbour ?? this.group()).nativeElement.focus();
    });
  }

  /** Infobulle d'une tuile : nom complet, suivi du nom français en interface française. */
  protected tileTitle(element: ElementRef): string {
    const frenchName = this.labels.frenchName(element);
    return frenchName === null ? element.name : `${element.name} (${frenchName})`;
  }

  protected countLabel(facet: RecapFacet): string {
    const parts: string[] = [];
    if (facet.changes > 0) {
      parts.push(`${this.format.number(facet.changes)} ${this.m().changeNoun(facet.changes)}`);
    }
    if (facet.bugfixes > 0) {
      parts.push(`${this.format.number(facet.bugfixes)} ${this.m().fixNoun(facet.bugfixes)}`);
    }
    return parts.length === 0 ? '' : `, ${parts.join(', ')}`;
  }

  protected toggleRow(kind: ElementKind): void {
    this.expanded.update((current) => {
      const next = new Set(current);
      if (!next.delete(kind)) {
        next.add(kind);
      }
      return next;
    });
  }

  protected remove(key: string, index: number): void {
    this.pendingFocus = { index, before: this.selection().length };
    this.toggled.emit(key);
  }

  protected clear(): void {
    this.pendingFocus = { index: 0, before: this.selection().length };
    this.cleared.emit();
  }

  /**
   * Entrée focalisée : elle devient l'arrêt Tab de sa rangée. Au clavier seulement, elle est
   * ramenée en vue (la rangée défile sans quitter la page) ; un toucher ne fait rien défiler, la
   * tuile voisine reste sous le doigt.
   */
  protected focused(kind: ElementKind, key: string, event: FocusEvent): void {
    this.lastFocused.update((current) => new Map(current).set(kind, key));
    const target = event.target as HTMLElement | null;
    if (target?.matches(':focus-visible')) {
      target.scrollIntoView?.({ block: 'nearest', inline: 'nearest' });
    }
  }

  /** Flèches, Début et Fin déplacent le focus entre les entrées rendues de la rangée. */
  protected move(event: KeyboardEvent, index: number): void {
    // Alt+flèche (retour du navigateur) et autres raccourcis restent au navigateur.
    const move = event.altKey || event.ctrlKey || event.metaKey ? undefined : MOVES[event.key];
    const entries = (
      event.currentTarget as HTMLElement
    ).parentElement?.querySelectorAll<HTMLElement>('.pr-galerie__entree');
    if (move === undefined || entries === undefined) {
      return;
    }
    const target = move(index, entries.length - 1, this.wide());
    if (target === index || target < 0 || target >= entries.length) {
      return;
    }
    event.preventDefault();
    entries[target].focus();
  }

  /** Arrêt Tab : la dernière entrée focalisée, sinon la première choisie, sinon la première. */
  private tabStop(kind: ElementKind, facets: readonly RecapFacet[]): string | null {
    const keys = facets.map((facet) => facet.element.key);
    const last = this.lastFocused().get(kind);
    if (last !== undefined && keys.includes(last)) {
      return last;
    }
    const selected = this.selectedKeys();
    return keys.find((key) => selected.has(key)) ?? keys[0] ?? null;
  }
}
