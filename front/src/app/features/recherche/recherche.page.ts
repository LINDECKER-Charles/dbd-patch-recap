import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  linkedSignal,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { IonContent } from '@ionic/angular';
import { map, tap } from 'rxjs';
import { ApiError } from '../../core/api/api-error';
import type { SearchChangeHit, SearchElementHit, SearchResult } from '../../core/api/contract';
import {
  normalizeTerm,
  SEARCH_DEFAULT_LIMIT,
  SEARCH_MAX_LIMIT,
  SEARCH_MIN_LENGTH,
  SearchService,
  termLength,
} from '../../core/data/search-service';
import { DOT } from '../../core/format/format';
import { Formatter } from '../../core/format/formatter';
import { COMMON_I18N } from '../../core/i18n/common.i18n';
import { injectMessages } from '../../core/i18n/i18n';
import { Labels } from '../../core/labels/labels';
import { AppLinks } from '../../core/navigation/app-links';
import { NetworkStatus } from '../../core/network/network-status';
import { PageBar } from '../../shared/layout/barre/barre';
import { NatureBadge } from '../../shared/ui/badge-nature/badge-nature';
import { Button } from '../../shared/ui/bouton/bouton';
import { SearchField } from '../../shared/ui/champ-recherche/champ-recherche';
import { OfflineBanner } from '../../shared/ui/etats/bandeau-hors-ligne';
import { ErrorState } from '../../shared/ui/etats/etat-erreur';
import { EmptyState } from '../../shared/ui/etats/etat-vide';
import { Skeleton } from '../../shared/ui/etats/squelette';
import { PatchTag } from '../../shared/ui/etiquette-patch/etiquette-patch';
import { Glyph } from '../../shared/ui/icone/icone';
import { ElementIcon } from '../../shared/ui/icone-element/icone-element';
import { highlightQuery, splitHighlights } from './highlight';
import { RecentSearches } from './recent-searches';
import { RECHERCHE_I18N } from './recherche.i18n';

/** Éléments puis lignes de notes montrés avant « Afficher tous les éléments » / « Afficher plus ». */
export const ELEMENTS_PREVIEW = 8;
export const CHANGES_PREVIEW = 10;

interface Answer {
  readonly term: string;
  readonly limit: number;
  readonly result: SearchResult;
}

type SearchState =
  | { readonly kind: 'idle' }
  | { readonly kind: 'loading' }
  | { readonly kind: 'offline' }
  | { readonly kind: 'error' }
  | { readonly kind: 'ready'; readonly answer: Answer; readonly loadingMore: boolean };

function hasResults(result: SearchResult): boolean {
  return result.elements.length + result.changes.length + result.patches.length > 0;
}

/**
 * E6 — Recherche (`/tabs/recherche?q=`), spec front §2.6. Réseau seulement (pas de recherche
 * locale au MVP) ; le terme vit dans l'URL, remplacée sans entrée d'historique.
 */
@Component({
  selector: 'app-recherche-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    IonContent,
    RouterLink,
    PageBar,
    Button,
    ElementIcon,
    EmptyState,
    ErrorState,
    Glyph,
    NatureBadge,
    OfflineBanner,
    PatchTag,
    SearchField,
    Skeleton,
  ],
  templateUrl: './recherche.page.html',
  styleUrl: './recherche.page.scss',
})
export class RecherchePage {
  private readonly searchService = inject(SearchService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly network = inject(NetworkStatus);
  protected readonly recent = inject(RecentSearches);
  protected readonly links = inject(AppLinks);
  protected readonly labels = inject(Labels);
  protected readonly format = inject(Formatter);
  protected readonly m = injectMessages(RECHERCHE_I18N);
  protected readonly common = injectMessages(COMMON_I18N);
  protected readonly dot = DOT;
  protected readonly minLength = SEARCH_MIN_LENGTH;

  /** Paramètre de requête `q`. */
  readonly q = input<string | undefined>(undefined);

  /** Saisie du champ ; l'écho de l'URL ne réécrit pas une saisie équivalente en cours. */
  protected readonly fieldValue = linkedSignal<string | undefined, string>({
    source: this.q,
    computation: (q, previous) => {
      const next = q ?? '';
      return previous !== undefined && normalizeTerm(previous.value) === normalizeTerm(next)
        ? previous.value
        : next;
    },
  });
  protected readonly term = linkedSignal(() => normalizeTerm(this.q() ?? ''));
  private readonly query = computed(() => {
    const term = this.term();
    return termLength(term) >= SEARCH_MIN_LENGTH ? term : undefined;
  });
  /** Plafond par liste : relevé au maximum par « Afficher plus » quand une liste l'atteint. */
  private readonly limit = linkedSignal({
    source: this.query,
    computation: () => SEARCH_DEFAULT_LIMIT,
  });

  private readonly results = rxResource({
    params: () => {
      const term = this.query();
      return term === undefined ? undefined : { term, limit: this.limit() };
    },
    stream: ({ params }) =>
      this.searchService.search(params.term, params.limit).pipe(
        tap((result) => {
          if (hasResults(result)) this.recent.add(params.term);
        }),
        map((result): Answer => ({ ...params, result })),
      ),
  });
  /** Dernière réponse du terme courant, gardée à l'écran pendant que « Afficher plus » relance. */
  private readonly lastAnswer = linkedSignal<Answer | undefined, Answer | undefined>({
    source: () => (this.results.hasValue() ? this.results.value() : undefined),
    computation: (next, previous) =>
      next ?? (previous?.value?.term === this.query() ? previous?.value : undefined),
  });

  protected readonly allElements = linkedSignal({ source: this.query, computation: () => false });
  protected readonly allChanges = linkedSignal({ source: this.query, computation: () => false });

  protected readonly state = computed<SearchState>(() => {
    if (this.query() === undefined) return { kind: 'idle' };
    if (this.results.status() === 'error') {
      const error = this.results.error();
      return error instanceof ApiError && error.isNetworkFailure
        ? { kind: 'offline' }
        : { kind: 'error' };
    }
    const answer = this.lastAnswer();
    return answer === undefined
      ? { kind: 'loading' }
      : { kind: 'ready', answer, loadingMore: this.results.isLoading() };
  });

  protected readonly offline = computed(
    () => !this.network.online() || this.state().kind === 'offline',
  );

  protected readonly view = computed(() => {
    const state = this.state();
    if (state.kind !== 'ready') return null;
    const { result, limit } = state.answer;
    const term = this.term();
    const elements = result.elements.map((hit) => this.elementHit(hit, term));
    const changes = result.changes.map((hit) => this.changeHit(hit));
    // Une liste qui atteint le plafond est tronquée : son compte n'est pas un total.
    const elementsCapped = elements.length >= limit;
    const changesCapped = changes.length >= limit;
    const canRaise = limit < SEARCH_MAX_LIMIT && !state.loadingMore;
    return {
      empty: !hasResults(result),
      counts: {
        elements: this.countLabel(elements.length, elementsCapped),
        elementCount: elements.length,
        changes: this.countLabel(changes.length, changesCapped),
        changeCount: changes.length,
        patches: result.patches.length,
      },
      elements: this.allElements() ? elements : elements.slice(0, ELEMENTS_PREVIEW),
      moreElements:
        (!this.allElements() && elements.length > ELEMENTS_PREVIEW) ||
        (this.allElements() && elementsCapped && canRaise),
      changes: this.allChanges() ? changes : changes.slice(0, CHANGES_PREVIEW),
      moreChanges:
        (!this.allChanges() && changes.length > CHANGES_PREVIEW) ||
        (this.allChanges() && changesCapped && canRaise),
      patches: result.patches.map((patch) => ({
        patch,
        name: this.labels.patchName(patch),
        link: this.links.patch(patch.id),
      })),
    };
  });

  protected onTermChange(value: string): void {
    const term = normalizeTerm(value);
    this.term.set(term);
    if (normalizeTerm(this.q() ?? '') !== term) {
      void this.router.navigate([], {
        relativeTo: this.route,
        queryParams: { q: term === '' ? null : term },
        queryParamsHandling: 'merge',
        replaceUrl: true,
      });
    }
  }

  /** Révèle toute la liste ; si elle est déjà entière mais tronquée, relève le plafond. */
  protected showAllElements(): void {
    this.revealOrRaise(this.allElements);
  }

  protected showMoreChanges(): void {
    this.revealOrRaise(this.allChanges);
  }

  private revealOrRaise(revealed: { (): boolean; set(value: boolean): void }): void {
    if (revealed()) {
      this.limit.set(SEARCH_MAX_LIMIT);
    } else {
      revealed.set(true);
    }
  }

  /** « 20+ » pour une liste tronquée par le plafond. */
  private countLabel(count: number, capped: boolean): string {
    return `${this.format.number(count)}${capped ? '+' : ''}`;
  }

  protected useRecent(term: string): void {
    this.fieldValue.set(term);
    this.onTermChange(term);
  }

  protected retry(): void {
    this.results.reload();
  }

  private elementHit(hit: SearchElementHit, term: string) {
    const { element } = hit;
    // Le nom français qui a trouvé l'élément s'affiche dans les deux langues : sans lui, le résultat
    // ne s'expliquerait pas.
    const matchedFrench = hit.match === 'french-name' ? hit.matchedAlias : null;
    const frenchName = matchedFrench ?? this.labels.frenchName(element);
    return {
      hit,
      link: this.links.element(element),
      name: highlightQuery(element.name, hit.match === 'name' ? term : ''),
      frenchName:
        frenchName === null ? null : highlightQuery(frenchName, matchedFrench === null ? '' : term),
      alias:
        hit.match === 'alias' && hit.matchedAlias !== null
          ? highlightQuery(hit.matchedAlias, term)
          : null,
      kind: this.labels.kind(element.kind),
      changes: `${this.format.number(hit.changeCount)} ${this.common().changeNoun(hit.changeCount)}`,
    };
  }

  private changeHit(hit: SearchChangeHit) {
    const { block, element } = hit;
    return {
      hit,
      link: this.links.patch(block.source.patchId, block.id),
      segments: splitHighlights(hit.snippet, hit.highlights),
      context:
        element === null ? this.labels.category(block.category) : this.labels.kind(element.kind),
    };
  }
}
