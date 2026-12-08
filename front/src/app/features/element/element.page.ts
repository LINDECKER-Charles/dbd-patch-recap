import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  type ElementRef as DomRef,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { NgTemplateOutlet } from '@angular/common';
import { Router, RouterLink } from '@angular/router';
import { IonContent } from '@ionic/angular';
import { ApiError } from '../../core/api/api-error';
import {
  type ChangeBlock,
  type ElementDetail,
  type ElementKind,
  type ElementRef,
  FACET_KINDS,
} from '../../core/api/contract';
import type { Loaded } from '../../core/data/network-first';
import { ElementsService } from '../../core/data/elements-service';
import { RecapService } from '../../core/data/recap-service';
import { DOT } from '../../core/format/format';
import { Formatter } from '../../core/format/formatter';
import { COMMON_I18N } from '../../core/i18n/common.i18n';
import { I18nService, injectMessages } from '../../core/i18n/i18n';
import { Labels } from '../../core/labels/labels';
import { MediaUrl } from '../../core/media/media-url';
import { AppLinks } from '../../core/navigation/app-links';
import { Preferences } from '../../core/preferences/preferences';
import { PageBar } from '../../shared/layout/barre/barre';
import { NatureBadge } from '../../shared/ui/badge-nature/badge-nature';
import { Button } from '../../shared/ui/bouton/bouton';
import { CategoryHeader } from '../../shared/ui/en-tete-categorie/en-tete-categorie';
import { OfflineBanner } from '../../shared/ui/etats/bandeau-hors-ligne';
import { ErrorState } from '../../shared/ui/etats/etat-erreur';
import { EmptyState } from '../../shared/ui/etats/etat-vide';
import { Skeleton } from '../../shared/ui/etats/squelette';
import { PatchTag } from '../../shared/ui/etiquette-patch/etiquette-patch';
import { type ArchivedSource, quoteOf, SourceSheet } from '../../shared/ui/feuille/feuille-source';
import { Glyph } from '../../shared/ui/icone/icone';
import { ElementIcon } from '../../shared/ui/icone-element/icone-element';
import { NoteLines } from '../../shared/ui/lignes-note/lignes-note';
import { SourceReference } from '../../shared/ui/reference-source/reference-source';
import {
  availableSince,
  changesWithin,
  historyView,
  intervalBounds,
  mentionsOf,
  officialSummary,
  recapActivity,
  resolveInterval,
} from './element-history';
import { ELEMENT_I18N } from './element.i18n';

/** État de l'écran, dérivé du chargement. */
type FicheState =
  | { readonly kind: 'loading' }
  | { readonly kind: 'ready'; readonly loaded: Loaded<ElementDetail> }
  | { readonly kind: 'not-found' }
  | { readonly kind: 'unsaved' }
  | { readonly kind: 'error' };

const ROLE_KINDS: ReadonlySet<ElementKind> = new Set<ElementKind>(['killer', 'survivor']);

let nextId = 0;

/**
 * E4 — Fiche élément (`element/:kind/:slug?debut=&fin=`), spec front §2.4. Réseau d'abord puis
 * fiche enregistrée ; un ancien slug suivi par l'API (301) remplace l'URL par le slug courant.
 */
@Component({
  selector: 'app-element-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    IonContent,
    NgTemplateOutlet,
    RouterLink,
    PageBar,
    Button,
    CategoryHeader,
    ElementIcon,
    EmptyState,
    ErrorState,
    Glyph,
    NatureBadge,
    NoteLines,
    OfflineBanner,
    PatchTag,
    Skeleton,
    SourceReference,
    SourceSheet,
  ],
  templateUrl: './element.page.html',
  styleUrl: './element.page.scss',
})
export class ElementPage {
  private readonly elements = inject(ElementsService);
  private readonly recaps = inject(RecapService);
  private readonly preferences = inject(Preferences);
  private readonly router = inject(Router);
  private readonly media = inject(MediaUrl);
  protected readonly links = inject(AppLinks);
  protected readonly labels = inject(Labels);
  protected readonly format = inject(Formatter);
  private readonly language = inject(I18nService).language;
  protected readonly m = injectMessages(ELEMENT_I18N);
  protected readonly common = injectMessages(COMMON_I18N);
  protected readonly backHref = this.links.currentTabUrl();
  protected readonly uid = `fiche-${++nextId}`;
  protected readonly dot = DOT;

  // Paramètres de route non requis : ion-router-outlet les lie juste après la création de la page.
  readonly kind = input<ElementKind | null>(null);
  readonly slug = input('');
  /** Début de l'intervalle transmis par l'écran d'origine, `YYYY-MM-DD`. */
  readonly debut = input<string | undefined>(undefined);
  readonly fin = input<string | undefined>(undefined);

  private readonly heading = viewChild<DomRef<HTMLElement>>('heading');
  private focused = false;
  private redirectedFrom: string | null = null;

  protected readonly showPtb = signal(this.preferences.current().showPtb);
  protected readonly mentionsOpen = signal(false);
  protected readonly archived = signal<ArchivedSource | null>(null);
  private readonly heroFailed = signal(false);

  private readonly detail = rxResource({
    params: () => {
      const kind = this.kind();
      const slug = this.slug();
      return kind !== null && slug !== '' ? { kind, slug } : undefined;
    },
    stream: ({ params }) => this.elements.detail(params.kind, params.slug),
  });

  protected readonly state = computed<FicheState>(() => {
    if (this.detail.status() === 'error') {
      const error = this.detail.error();
      if (error instanceof ApiError && error.is('not-found')) return { kind: 'not-found' };
      if (error instanceof ApiError && error.isNetworkFailure) return { kind: 'unsaved' };
      return { kind: 'error' };
    }
    const loaded = this.detail.hasValue() ? this.detail.value() : undefined;
    return loaded === undefined ? { kind: 'loading' } : { kind: 'ready', loaded };
  });

  private readonly data = computed(() => {
    const state = this.state();
    return state.kind === 'ready' ? state.loaded.data : null;
  });

  protected readonly interval = computed(() =>
    resolveInterval(this.debut(), this.fin(), this.preferences.current().lastPlayed),
  );

  protected readonly view = computed(() => {
    const detail = this.data();
    if (detail === null) return null;
    const element = detail.element;
    const interval = this.interval();
    const history = historyView(detail.history, this.showPtb(), interval);
    return {
      detail,
      element,
      typeLabel: this.labels.kind(element.kind),
      showKind: element.role === null || !ROLE_KINDS.has(element.kind),
      frenchName:
        this.language() === 'fr' && element.nameFr && element.nameFr !== element.name
          ? element.nameFr
          : null,
      since: availableSince(detail),
      summary: officialSummary(detail.officialSummary, this.language()),
      // Sans texte actuel : périmé par des changements partiels, sinon aucun texte complet (api.md).
      currentStateMissing:
        detail.currentStateGap === 'outdated'
          ? this.common().netOutdated
          : this.common().noFullText,
      changeCount: interval === null ? null : changesWithin(detail.history, interval),
      ptbCount: detail.history.filter(
        (entry) => entry.patch.channel === 'ptb' && entry.blocks.length > 0,
      ).length,
      rows: history.rows,
      markerIndex: history.markerIndex,
      mentions: mentionsOf(detail.history, this.showPtb()),
      children: detail.children.filter((group) => group.elements.length > 0),
      hero: this.heroFailed() ? null : this.heroOf(detail),
    };
  });

  protected readonly netLink = computed(() => {
    const view = this.view();
    const interval = this.interval();
    if (view === null || interval === null) return null;
    return this.links.netState(view.element, intervalBounds(interval));
  });

  /**
   * Récap depuis la dernière partie, tel que l'écran Récap l'ouvre (préférence PTB comprise) : la
   * fiche en lit les facettes pour savoir ce que le lien affichera. Servi du cache quand le récap
   * vient d'être vu. Sans réseau ni récap enregistré pour cette période, la fiche ne dit rien
   * (ni lien, ni « aucun changement ») plutôt que d'affirmer sans preuve.
   */
  private readonly recapQuery = computed(
    () => {
      const lastPlayed = this.preferences.current().lastPlayed;
      const kind = this.data()?.element.kind;
      return lastPlayed === null || kind === undefined || !FACET_KINDS.includes(kind)
        ? undefined
        : { from: lastPlayed, includePtb: this.preferences.current().showPtb };
    },
    { equal: (a, b) => a?.from === b?.from && a?.includePtb === b?.includePtb },
  );
  private readonly sinceLastGameRecap = rxResource({
    params: this.recapQuery,
    stream: ({ params }) => this.recaps.load(params),
  });

  private readonly recapSince = computed(() => {
    const view = this.view();
    if (view === null || !this.sinceLastGameRecap.hasValue()) return null;
    const activity = recapActivity(this.sinceLastGameRecap.value().data, view.element.key);
    return {
      changes: activity?.changes ?? 0,
      link: activity === null ? null : this.links.recapOf(view.element),
    };
  });
  protected readonly recapLink = computed(() => this.recapSince()?.link ?? null);
  protected readonly nothingSinceLastGame = computed(() => this.recapSince()?.link === null);

  /**
   * Compte à côté des liens. Depuis la dernière partie, c'est celui du récap que le lien ouvre
   * (blocs, « changements ») ; sinon le nombre de patchs de la période, en « modifications ».
   */
  protected readonly countLine = computed(() => {
    const view = this.view();
    const interval = this.interval();
    if (view === null || interval === null) return null;
    const m = this.m();
    if (interval.sinceLastGame && this.recapQuery() !== undefined) {
      const changes = this.recapSince()?.changes ?? 0;
      return changes > 0 ? { count: changes, label: m.changesSinceLastGame(changes) } : null;
    }
    const edits = view.changeCount ?? 0;
    if (edits === 0) return null;
    return {
      count: edits,
      label: interval.sinceLastGame ? m.editsSinceLastGame(edits) : m.editsInPeriod(edits),
    };
  });

  constructor() {
    effect(() => this.redirectToCanonicalSlug());
    effect(() => {
      const heading = this.heading();
      if (heading !== undefined && !this.focused) {
        this.focused = true;
        heading.nativeElement.focus({ preventScroll: true });
      }
    });
  }

  protected elementLink(ref: Pick<ElementRef, 'kind' | 'slug'>) {
    return this.links.element(ref);
  }

  protected retry(): void {
    this.detail.reload();
  }

  protected backToSearch(): void {
    const link = this.links.tab('recherche');
    void this.router.navigate(link.commands);
  }

  protected togglePtb(): void {
    this.showPtb.update((shown) => !shown);
  }

  protected toggleMentions(): void {
    this.mentionsOpen.update((open) => !open);
  }

  protected openArchived(block: ChangeBlock): void {
    this.archived.set({ source: block.source, quote: quoteOf(block.lines) });
  }

  protected onHeroError(): void {
    this.heroFailed.set(true);
  }

  private heroOf(
    detail: ElementDetail,
  ): { background: string | null; render: string | null } | null {
    const background = this.media.resolve(detail.media.background);
    const render = this.media.resolve(detail.media.render);
    return background === null && render === null ? null : { background, render };
  }

  /** L'API suit un ancien slug (301) : l'URL prend le slug courant, sans nouvelle entrée d'historique. */
  private redirectToCanonicalSlug(): void {
    const detail = this.data();
    const kind = this.kind();
    const slug = this.slug();
    if (detail === null || kind === null) return;
    const canonical = detail.element;
    const requested = `${kind}:${slug}`;
    if ((canonical.kind === kind && canonical.slug === slug) || this.redirectedFrom === requested) {
      return;
    }
    this.redirectedFrom = requested;
    const link = this.links.element(canonical);
    void this.router.navigate(link.commands, {
      queryParamsHandling: 'preserve',
      replaceUrl: true,
    });
  }
}
