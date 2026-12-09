import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  ElementRef as DomRef,
  inject,
  Injector,
  input,
  signal,
  untracked,
} from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import {
  IonContent,
  IonRefresher,
  IonRefresherContent,
  type RefresherCustomEvent,
} from '@ionic/angular';
import {
  catchError,
  combineLatest,
  EMPTY,
  filter,
  forkJoin,
  map,
  type Observable,
  of,
  switchMap,
} from 'rxjs';
import type {
  Category,
  ElementRef,
  Nature,
  PatchRef,
  PatchSummary,
  Recap,
} from '../../core/api/contract';
import { ElementsService } from '../../core/data/elements-service';
import { includesPtb, recapQueryId, type RecapQuery } from '../../core/data/interval-query';
import { type LoadState, loadedOf, toLoadState } from '../../core/data/load-state';
import { MetaService } from '../../core/data/meta-service';
import { PatchesService } from '../../core/data/patches-service';
import { RecapService } from '../../core/data/recap-service';
import { DOT } from '../../core/format/format';
import { Formatter } from '../../core/format/formatter';
import { COMMON_I18N } from '../../core/i18n/common.i18n';
import { injectMessages } from '../../core/i18n/i18n';
import { Labels } from '../../core/labels/labels';
import { type AppLink, AppLinks, type LinkInterval } from '../../core/navigation/app-links';
import { Preferences, type RoleFilter } from '../../core/preferences/preferences';
import { PageBar } from '../../shared/layout/barre/barre';
import { FilterBar, type FilterOption } from '../../shared/ui/barre-filtres/barre-filtres';
import { CATEGORY_PICTO, NATURE_PICTO } from '../../shared/ui/picto/pictos';
import { FilterGallery } from '../../shared/ui/galerie-filtres/galerie-filtres';
import { ChangeCard } from '../../shared/ui/carte-changement/carte-changement';
import { CategoryHeader } from '../../shared/ui/en-tete-categorie/en-tete-categorie';
import { RecapHeader } from '../../shared/ui/en-tete-recap/en-tete-recap';
import { PatchTag } from '../../shared/ui/etiquette-patch/etiquette-patch';
import { Sheet } from '../../shared/ui/feuille/feuille';
import { type ArchivedSource, SourceSheet } from '../../shared/ui/feuille/feuille-source';
import { OfflineBanner } from '../../shared/ui/etats/bandeau-hors-ligne';
import { ErrorState } from '../../shared/ui/etats/etat-erreur';
import { EmptyState } from '../../shared/ui/etats/etat-vide';
import { Skeleton, type SkeletonShape } from '../../shared/ui/etats/squelette';
import { Glyph } from '../../shared/ui/icone/icone';
import { ElementIcon } from '../../shared/ui/icone-element/icone-element';
import { RoleSelector } from '../../shared/ui/selecteur-role/selecteur-role';
import { PatchBugfixes } from './correctifs/correctifs-patch';
import { PeriodForm, type PeriodInitial } from './period/period-form';
import type { PeriodSelection } from './period/period';
import { RECAP_I18N } from './recap.i18n';
import {
  facetRows,
  keepRole,
  parseFacetKey,
  selectedElements,
  toggleElement,
  unknownKeys,
  viewRole,
} from './recap-facets';
import { parseRecapUrl, type RecapUrlState, recapUrlParams } from './recap-url';
import {
  bugfixesExpanded,
  bugfixGroups,
  chronoGroups,
  filterRecap,
  gapsWithin,
  isEmptyRecap,
  isFiltered,
  type KeyRoles,
  keyRoles,
  netGroups,
  presentCategories,
  presentNatures,
  type RecapCard,
  type RecapFilters,
  visibleNewElements,
} from './recap-view';

const LOADING_SHAPES: readonly SkeletonShape[] = ['title', 'line', 'role', 'card', 'card'];

/** Un filtre actif, nommé dans le résumé des résultats ; `lang` pour un nom anglais du jeu. */
interface ActiveFilter {
  readonly key: string;
  readonly label: string;
  readonly lang: string | null;
}

/**
 * E1 — Récap (UC1, F1 à F4, F8). Un récap est chargé par période (et PTB) ; rôle, natures,
 * catégories, éléments (galerie de filtres), vue et repli des correctifs se calculent sur l'appareil.
 * Tout l'état partageable vit dans l'URL ; rôle et PTB absents de l'URL suivent les préférences.
 * Parcours (ADR 0012) : la période choisie mène à l'étape « Que voulez-vous voir ? », qui mène à la
 * chronologie ; les filtres s'y rouvrent dans une feuille. Les filtres s'appliquent au geste, à
 * l'étape comme dans la feuille : aucun brouillon, l'URL reste la seule source.
 */
@Component({
  selector: 'app-recap-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    NgTemplateOutlet,
    RouterLink,
    IonContent,
    IonRefresher,
    IonRefresherContent,
    PageBar,
    RecapHeader,
    RoleSelector,
    FilterBar,
    FilterGallery,
    CategoryHeader,
    ChangeCard,
    PatchTag,
    PatchBugfixes,
    ElementIcon,
    Glyph,
    Skeleton,
    EmptyState,
    ErrorState,
    OfflineBanner,
    PeriodForm,
    Sheet,
    SourceSheet,
  ],
  templateUrl: './recap.page.html',
  styleUrls: ['./recap-forms.css', './recap.page.css'],
})
export class RecapPage {
  protected readonly m = injectMessages(RECAP_I18N);
  protected readonly common = injectMessages(COMMON_I18N);
  protected readonly labels = inject(Labels);
  protected readonly format = inject(Formatter);
  private readonly links = inject(AppLinks);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly preferences = inject(Preferences);
  private readonly recaps = inject(RecapService);
  private readonly patches = inject(PatchesService);
  private readonly metaService = inject(MetaService);
  private readonly elementsService = inject(ElementsService);
  private readonly host = inject<DomRef<HTMLElement>>(DomRef);
  private readonly injector = inject(Injector);
  protected readonly loadingShapes = LOADING_SHAPES;
  protected readonly dot = DOT;

  // Paramètres de requête liés par le routeur (noms : RecapParams). Jamais requis.
  readonly debut = input<string | null | undefined>(undefined);
  readonly debutVersion = input<string | null | undefined>(undefined);
  readonly fin = input<string | null | undefined>(undefined);
  readonly vue = input<string | null | undefined>(undefined);
  readonly role = input<string | null | undefined>(undefined);
  readonly nature = input<string | null | undefined>(undefined);
  readonly cat = input<string | null | undefined>(undefined);
  readonly elements = input<string | null | undefined>(undefined);
  /** Ancien paramètre à une seule clé (liens partagés avant la galerie). */
  readonly element = input<string | null | undefined>(undefined);
  readonly ptb = input<string | null | undefined>(undefined);
  readonly correctifs = input<string | null | undefined>(undefined);
  readonly etape = input<string | null | undefined>(undefined);

  protected readonly url = computed(() =>
    parseRecapUrl({
      from: this.debut(),
      fromVersion: this.debutVersion(),
      to: this.fin(),
      view: this.vue(),
      role: this.role(),
      natures: this.nature(),
      categories: this.cat(),
      elements: this.elements(),
      legacyElement: this.element(),
      ptb: this.ptb(),
      bugfixes: this.correctifs(),
      step: this.etape(),
    }),
  );

  protected readonly lastPlayed = computed(() => this.preferences.current().lastPlayed);
  /**
   * Rôle de l'URL, sinon la préférence ; un élément choisi de l'autre rôle (lien partagé sans
   * `role=`) fait passer la vue aux deux rôles, sans toucher la préférence.
   */
  protected readonly activeRole = computed<RoleFilter>(
    () =>
      this.url().role ??
      viewRole(this.preferences.current().preferredRole, this.url().elements, this.roles()),
  );
  protected readonly showPtb = computed(() => this.url().ptb ?? this.preferences.current().showPtb);
  protected readonly filters = computed<RecapFilters>(() => ({
    role: this.activeRole(),
    natures: this.url().natures,
    categories: this.url().categories,
    elements: this.url().elements,
  }));

  /** Requête de la période ; null au premier lancement (aucune date de dernière partie). */
  protected readonly query = computed<RecapQuery | null>(
    () => {
      const url = this.url();
      const to = url.to ?? undefined;
      const includePtb = this.showPtb();
      if (url.from !== null) {
        return { from: url.from, to, includePtb };
      }
      if (url.fromVersion !== null) {
        return { fromVersion: url.fromVersion, to, includePtb };
      }
      const last = this.lastPlayed();
      return last === null ? null : { from: last, includePtb };
    },
    { equal: sameQuery },
  );
  protected readonly welcome = computed(() => this.query() === null);

  private readonly reloads = signal(0);
  protected readonly state = toSignal(
    combineLatest([toObservable(this.query), toObservable(this.reloads)]).pipe(
      switchMap(([query]) =>
        query === null
          ? of<LoadState<Recap>>({ status: 'loading' })
          : toLoadState(this.recaps.load(query), () => this.recaps.latest()),
      ),
    ),
    { initialValue: { status: 'loading' } as LoadState<Recap> },
  );

  protected readonly loaded = computed(() => loadedOf(this.state()));
  protected readonly recap = computed(() => this.loaded()?.data ?? null);
  /** Rôle des clés de facettes : filtres de rôle des correctifs et des éléments choisis. */
  protected readonly roles = computed<KeyRoles>(() => {
    const recap = this.recap();
    return recap === null ? new Map() : keyRoles(recap);
  });
  /**
   * Clé du récap servi hors ligne à la place de la période demandée (dernier récap enregistré) :
   * liens et formulaire suivent alors la donnée affichée, pas l'URL.
   */
  private readonly substituteId = computed(() => {
    const state = this.state();
    const query = this.query();
    return state.status === 'ready' &&
      state.substituteId !== undefined &&
      (query === null || state.substituteId !== recapQueryId(query))
      ? state.substituteId
      : null;
  });
  protected readonly errorView = computed(() => {
    const state = this.state();
    if (state.status !== 'error') {
      return null;
    }
    if (state.error.is('invalid-interval')) {
      return { kind: 'period' as const, title: this.m().invalidPeriod };
    }
    if (state.error.is('unknown-version')) {
      return { kind: 'period' as const, title: this.m().unknownVersion };
    }
    return { kind: 'retry' as const, title: this.m().errorTitle };
  });
  /** Un seul h1 : celui de l'en-tête de récap ou de l'accueil, sinon le titre de barre. */
  protected readonly barHeading = computed(() => !this.welcome() && this.recap() === null);

  // ---------- Dérivations ----------

  protected readonly empty = computed(() => {
    const recap = this.recap();
    return recap !== null && isEmptyRecap(recap);
  });
  protected readonly filtered = computed(() => {
    const recap = this.recap();
    return recap === null ? null : filterRecap(recap, this.filters(), this.roles());
  });
  /** Barre de filtres : blocs de changement, comme l'en-tête ; les correctifs ont leur compte. */
  protected readonly changeCount = computed(() => this.filtered()?.changeCount ?? 0);
  protected readonly filteredOut = computed(() => {
    const filtered = this.filtered();
    return (
      filtered !== null &&
      filtered.changeCount === 0 &&
      filtered.bugfixCount === 0 &&
      this.newElements().length === 0
    );
  });
  protected readonly anyFilter = computed(() => isFiltered(this.filters()) || this.showPtb());
  protected readonly netCategories = computed(() => {
    const filtered = this.filtered();
    return filtered === null ? [] : netGroups(filtered);
  });
  /** Éléments apparus sur la période, en tête du nouveau contenu (vue état net). */
  protected readonly newElements = computed(() => {
    const recap = this.recap();
    return recap === null ? [] : visibleNewElements(recap, this.filters());
  });
  /** Groupes de la vue état net ; « Nouveau contenu » existe dès qu'un élément est apparu. */
  protected readonly netSections = computed(() => {
    const groups = this.netCategories();
    return this.newElements().length === 0 || groups.some((g) => g.category === 'new-content')
      ? groups
      : [{ category: 'new-content' as const, changeCount: 0, cards: [] }, ...groups];
  });
  protected readonly chronoPatches = computed(() => {
    const filtered = this.filtered();
    const recap = this.recap();
    return filtered === null || recap === null ? [] : chronoGroups(filtered, recap.patches);
  });
  protected readonly bugfixPatches = computed(() => {
    const filtered = this.filtered();
    const recap = this.recap();
    return filtered === null || recap === null ? [] : bugfixGroups(filtered, recap.patches);
  });
  protected readonly bugfixCount = computed(() => this.filtered()?.bugfixCount ?? 0);
  protected readonly bugfixesOpen = computed(() => {
    const filtered = this.filtered();
    return filtered !== null && bugfixesExpanded(this.url().bugfixes, this.filters(), filtered);
  });

  /** Natures présentes sur la période (et déjà choisies) : aucune puce ne retient rien d'office. */
  protected readonly natureOptions = computed<readonly FilterOption[]>(() => {
    const recap = this.recap();
    return recap === null
      ? []
      : presentNatures(recap, this.url().natures).map((nature) => ({
          key: nature,
          label: this.labels.nature(nature),
          picto: NATURE_PICTO[nature],
        }));
  });
  protected readonly categoryOptions = computed<readonly FilterOption[]>(() => {
    const recap = this.recap();
    return recap === null
      ? []
      : presentCategories(recap, this.url().categories).map((category) => ({
          key: category,
          label: this.labels.category(category),
          picto: CATEGORY_PICTO[category],
        }));
  });
  /** Galerie de filtres : rangées du rôle actif et éléments choisis. */
  protected readonly galleryRows = computed(() => {
    const recap = this.recap();
    return recap === null ? [] : facetRows(recap, this.activeRole(), this.roles());
  });
  /** Clés choisies absentes des facettes de la période (lien de fiche, autre période). */
  private readonly unknownKeys = computed(
    () => {
      const recap = this.recap();
      return recap === null ? [] : unknownKeys(recap, this.url().elements);
    },
    { equal: (a, b) => a.join() === b.join() },
  );
  /** Leur élément, lu sur leur fiche (réseau puis cache) : la puce porte un nom, jamais une clé. */
  private readonly resolvedElements = toSignal(
    toObservable(this.unknownKeys).pipe(switchMap((keys) => this.resolveElements(keys))),
    { initialValue: new Map<string, ElementRef>() as ReadonlyMap<string, ElementRef> },
  );
  protected readonly gallerySelection = computed(() => {
    const recap = this.recap();
    return recap === null
      ? []
      : selectedElements(recap, this.url().elements, this.resolvedElements());
  });
  /** Après une sélection, la barre des puces mène aux résultats : changements, sinon correctifs. */
  protected readonly resultsLabel = computed(() => {
    const changes = this.changeCount();
    const fixes = this.bugfixCount();
    if (changes > 0) {
      return this.m().seeChanges(this.format.number(changes), changes);
    }
    return fixes > 0 ? this.m().seeFixes(this.format.number(fixes), fixes) : this.m().seeResults;
  });
  /** Étape des filtres : seulement sur un récap chargé ; chargement, erreur et vide gardent leur état. */
  protected readonly filterStep = computed(() => this.url().step === 'filters');
  /** Filtres actifs, dans l'ordre du panneau : rôle, éléments, natures, PTB, catégories. */
  protected readonly activeFilters = computed<readonly ActiveFilter[]>(() => {
    const role = this.activeRole();
    const url = this.url();
    return [
      ...(role === 'both'
        ? []
        : [{ key: `role:${role}`, label: this.labels.role(role), lang: null }]),
      ...this.gallerySelection().map((chosen) => ({
        key: chosen.key,
        label: chosen.label,
        lang: 'en',
      })),
      ...url.natures.map((nature) => ({
        key: `nature:${nature}`,
        label: this.labels.nature(nature),
        lang: null,
      })),
      ...(this.showPtb() ? [{ key: 'ptb', label: this.m().ptbIncluded, lang: null }] : []),
      ...url.categories.map((category) => ({
        key: `cat:${category}`,
        label: this.labels.category(category),
        lang: null,
      })),
    ];
  });

  // ---------- En-tête ----------

  protected readonly sinceLastGame = computed(() => {
    const recap = this.recap();
    const url = this.url();
    const last = this.lastPlayed();
    return (
      recap !== null &&
      last !== null &&
      recap.interval.from === last &&
      url.fromVersion === null &&
      url.to === null
    );
  });
  protected readonly showRelaunch = computed(
    () => this.lastPlayed() !== null && this.recap() !== null && !this.sinceLastGame(),
  );
  protected readonly coverageWarning = computed(() => {
    const coverage = this.recap()?.coverage;
    return coverage?.startsBeforeFloor
      ? this.m().coverageWarning(coverage.floorVersion, this.format.date(coverage.floorDate))
      : null;
  });
  /** Versions live absentes au milieu de la période : « Ne jamais deviner ». */
  protected readonly gapWarning = computed(() => {
    const recap = this.recap();
    const gaps = recap === null ? [] : gapsWithin(recap);
    return gaps.length === 0 ? null : this.m().coverageGaps(gaps);
  });
  protected readonly emptyPeriodTitle = computed(() => {
    const interval = this.recap()?.interval;
    if (interval === undefined) {
      return '';
    }
    const range = this.format.range(interval.from, interval.to);
    return this.m().emptyPeriod(range.start, range.end);
  });

  // ---------- Feuilles ----------

  protected readonly periodOpen = signal(false);
  protected readonly filtersOpen = signal(false);
  protected readonly archivedSource = signal<ArchivedSource | null>(null);
  protected readonly periodInitial = computed<PeriodInitial>(() => {
    const url = this.url();
    const interval = this.recap()?.interval;
    if (this.substituteId() !== null && interval !== undefined) {
      return {
        from: interval.from,
        fromVersion: null,
        to: interval.toIsLatest ? null : interval.to,
      };
    }
    return url.from === null && url.fromVersion === null
      ? { from: this.lastPlayed(), fromVersion: null, to: url.to }
      : { from: url.from, fromVersion: url.fromVersion, to: url.to };
  });

  /** Ouvertures du formulaire de période (accueil ou feuille) : chacune relit versions et plancher. */
  private readonly formRequests = signal(0);
  private readonly formOpened = toObservable(this.formRequests).pipe(
    filter((requests) => requests > 0),
  );
  /**
   * Versions live du sélecteur, (re)chargées à chaque ouverture du formulaire : un échec hors ligne
   * se rattrape à l'ouverture suivante. [] avant la première réponse, null en échec.
   */
  protected readonly versions = toSignal(
    this.formOpened.pipe(
      switchMap(() =>
        this.patches.list(false).pipe(
          map((loaded): readonly PatchRef[] | null =>
            loaded.data.patches.filter((patch) => patch.channel === 'live'),
          ),
          catchError(() => of(null)),
        ),
      ),
    ),
    { initialValue: [] as readonly PatchRef[] },
  );
  /**
   * Plancher de couverture de la méta (réseau puis cache), pour « Depuis le début » quand aucun
   * récap n'est chargé : accueil, ou feuille ouverte après une erreur de période. Un échec garde
   * le plancher déjà connu.
   */
  private readonly metaFloorDate = toSignal(
    this.formOpened.pipe(
      switchMap(() =>
        this.recap() !== null
          ? EMPTY
          : this.metaService.load().pipe(
              map((loaded): string | null => loaded.data.coverage.floorDate),
              catchError(() => EMPTY),
            ),
      ),
    ),
    { initialValue: null },
  );
  protected readonly floorDate = computed(
    () => this.recap()?.coverage.floorDate ?? this.metaFloorDate(),
  );

  constructor() {
    effect(() => {
      if (this.welcome() || this.periodOpen()) {
        untracked(() => this.formRequests.update((requests) => requests + 1));
      }
    });
  }

  // ---------- Liens ----------

  /** Intervalle des liens de fiche et d'état net : celui de la donnée affichée. */
  private readonly linkInterval = computed<LinkInterval | undefined>(() => {
    const recap = this.recap();
    if (recap === null) {
      return undefined;
    }
    const substitute = this.substituteId();
    const { interval } = recap;
    if (substitute !== null) {
      const includePtb = includesPtb(substitute);
      return interval.toIsLatest
        ? { from: interval.from, includePtb }
        : { from: interval.from, to: interval.to, includePtb };
    }
    const to = this.url().to;
    const includePtb = this.showPtb();
    return to === null
      ? { from: interval.from, includePtb }
      : { from: interval.from, to, includePtb };
  });

  /** Élément de la carte ; pour un correctif, le plus précis du chemin du bloc. */
  protected cardElement(card: RecapCard): ElementRef | null {
    return card.element === undefined ? (card.block.elementPath.at(-1) ?? null) : card.element;
  }

  protected elementLink(element: ElementRef | null | undefined): AppLink | null {
    return element ? this.links.element(element, this.linkInterval()) : null;
  }

  protected stepsLink(card: RecapCard): AppLink | null {
    const interval = this.linkInterval();
    return card.stepCount >= 2 && card.element && interval !== undefined
      ? this.links.netState(card.element, interval)
      : null;
  }

  protected patchLink(patch: PatchRef): AppLink {
    return this.links.patch(patch.id);
  }

  protected patchName(patch: PatchRef): { text: string; isContent: boolean } {
    const summary: PatchSummary | undefined = this.recap()?.patches.find(
      (candidate) => candidate.id === patch.id,
    );
    return this.labels.patchName(summary ?? patch);
  }

  // ---------- Actions ----------

  protected setRole(value: string): void {
    const role: RoleFilter = value === 'killer' || value === 'survivor' ? value : 'both';
    this.preferences.setPreferredRole(role);
    this.navigate({ role, elements: keepRole(this.url().elements, this.roles(), role) });
  }

  protected setNatures(natures: readonly string[]): void {
    this.navigate({ natures: natures as readonly Nature[] });
  }

  protected setCategories(categories: readonly string[]): void {
    this.navigate({ categories: categories as readonly Category[] });
  }

  /** Le rôle de la vue part avec la sélection : le lien partagé montre ce que l'on voit. */
  protected toggleElement(key: string): void {
    this.navigate({ elements: toggleElement(this.url().elements, key), role: this.activeRole() });
  }

  /** L'étape cède la place aux résultats, lus depuis le haut : titre du récap focalisé. */
  protected showTimeline(): void {
    void this.navigate({ step: 'results' }).then(() =>
      afterNextRender(() => this.revealTop(true), { injector: this.injector }),
    );
  }

  protected clearElements(): void {
    this.navigate({ elements: [] });
  }

  protected togglePtb(): void {
    this.navigate({ ptb: !this.showPtb() });
  }

  protected toggleView(): void {
    this.navigate({ view: this.url().view === 'net' ? 'chrono' : 'net' });
  }

  protected toggleBugfixes(): void {
    this.navigate({ bugfixes: !this.bugfixesOpen() });
  }

  /** Revient aux deux rôles et sans PTB pour cette vue, sans toucher les préférences. */
  protected clearFilters(): void {
    const preferences = this.preferences.current();
    this.navigate({
      role: preferences.preferredRole === 'both' ? null : 'both',
      natures: [],
      categories: [],
      elements: [],
      ptb: preferences.showPtb ? false : null,
    });
  }

  protected relaunch(): void {
    this.navigate({ from: null, fromVersion: null, to: null });
  }

  /** Une période choisie (accueil ou feuille) mène à l'étape des filtres, lue depuis le haut. */
  protected applyPeriod(selection: PeriodSelection): void {
    if (selection.remember && selection.from !== undefined) {
      this.preferences.setLastPlayed(selection.from);
    }
    this.periodOpen.set(false);
    void this.navigate({
      from: selection.from ?? null,
      fromVersion: selection.fromVersion ?? null,
      to: selection.to ?? null,
      step: 'filters',
    }).then(() => afterNextRender(() => this.revealTop(false), { injector: this.injector }));
  }

  protected retry(): void {
    this.reloads.update((count) => count + 1);
  }

  protected refresh(event: RefresherCustomEvent): void {
    this.retry();
    void event.target.complete();
  }

  private resolveElements(keys: readonly string[]): Observable<ReadonlyMap<string, ElementRef>> {
    const lookups = keys.flatMap((key) => {
      const parsed = parseFacetKey(key);
      return parsed === null
        ? []
        : [
            this.elementsService.detail(parsed.kind, parsed.slug).pipe(
              map((loaded) => [key, loaded.data.element] as const),
              catchError(() => of(null)),
            ),
          ];
    });
    return lookups.length === 0
      ? of(new Map())
      : forkJoin(lookups).pipe(
          map((entries) => new Map(entries.filter((entry) => entry !== null))),
        );
  }

  /**
   * Page défilée en haut ; le titre du récap prend le focus s'il est demandé et rendu (pendant un
   * chargement, il n'existe pas encore).
   */
  private revealTop(focusTitle: boolean): void {
    const root = this.host.nativeElement;
    void root.querySelector('ion-content')?.scrollToTop?.(0);
    if (focusTitle) {
      root.querySelector<HTMLElement>('.pr-recap__titre')?.focus({ preventScroll: true });
    }
  }

  private navigate(patch: Partial<RecapUrlState>): Promise<boolean> {
    return this.router.navigate([], {
      relativeTo: this.route,
      queryParams: recapUrlParams({ ...this.url(), ...patch }),
      replaceUrl: true,
    });
  }
}

function sameQuery(a: RecapQuery | null, b: RecapQuery | null): boolean {
  return (
    a === b ||
    (a !== null &&
      b !== null &&
      a.from === b.from &&
      a.fromVersion === b.fromVersion &&
      a.to === b.to &&
      a.includePtb === b.includePtb)
  );
}
