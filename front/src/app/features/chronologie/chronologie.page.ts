import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  linkedSignal,
  untracked,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { IonContent, type RefresherCustomEvent } from '@ionic/angular';
import { IonRefresher } from '@ionic/angular/ion-refresher';
import { IonRefresherContent } from '@ionic/angular/ion-refresher-content';
import { errorOf, loadedOf, resourceLoadState } from '../../core/data/load-state';
import { PatchesService } from '../../core/data/patches-service';
import { Formatter } from '../../core/format/formatter';
import { COMMON_I18N } from '../../core/i18n/common.i18n';
import { injectMessages } from '../../core/i18n/i18n';
import { Labels } from '../../core/labels/labels';
import { Preferences } from '../../core/preferences/preferences';
import { PageBar } from '../../shared/layout/barre/barre';
import { FilterBar, type FilterOption } from '../../shared/ui/barre-filtres/barre-filtres';
import { PATCH_TYPE_PICTO } from '../../shared/ui/picto/pictos';
import { Button } from '../../shared/ui/bouton/bouton';
import { TimelineItem } from '../../shared/ui/element-chronologie/element-chronologie';
import { OfflineBanner } from '../../shared/ui/etats/bandeau-hors-ligne';
import { ErrorState } from '../../shared/ui/etats/etat-erreur';
import { EmptyState } from '../../shared/ui/etats/etat-vide';
import { Skeleton, type SkeletonShape } from '../../shared/ui/etats/squelette';
import { CHRONOLOGIE_I18N } from './chronologie.i18n';
import {
  buildJournal,
  filterTimeline,
  isLivePatchType,
  isPtb,
  LIVE_PATCH_TYPES,
  type LivePatchType,
  parsePtbFlag,
  parseTypeFilter,
  serializeTypeFilter,
  sortNewestFirst,
} from './timeline-journal';

const SKELETON: readonly SkeletonShape[] = ['role', 'line', 'row', 'row', 'row', 'row'];

function sameTypes(a: readonly LivePatchType[], b: readonly LivePatchType[]): boolean {
  return a.length === b.length && a.every((type, index) => type === b[index]);
}

/**
 * E2 — Chronologie (UC2, F5). Tous les patchs, PTB comprises, sont chargés une fois : la bascule
 * PTB et le filtre de type se calculent sur l'appareil, instantanés et disponibles hors ligne.
 * Les filtres vivent dans l'URL (`types`, `ptb`) ; sans `ptb`, la préférence de l'appareil s'applique.
 */
@Component({
  selector: 'app-chronologie-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    IonContent,
    IonRefresher,
    IonRefresherContent,
    PageBar,
    FilterBar,
    Button,
    TimelineItem,
    OfflineBanner,
    ErrorState,
    EmptyState,
    Skeleton,
  ],
  templateUrl: './chronologie.page.html',
  styles: `
    .app-journal {
      display: grid;
    }

    .app-repere--incomplet {
      margin-bottom: var(--espace-2);

      span {
        background: var(--surface-haute);
        color: var(--texte);
      }

      &::after {
        border-top-color: var(--texte-discret);
      }
    }

    .app-repere__aide {
      margin-bottom: var(--espace-4);
    }
  `,
})
export class ChronologiePage {
  private readonly patchesService = inject(PatchesService);
  private readonly preferences = inject(Preferences);
  private readonly labels = inject(Labels);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  protected readonly format = inject(Formatter);
  protected readonly m = injectMessages(CHRONOLOGIE_I18N);
  protected readonly common = injectMessages(COMMON_I18N);
  protected readonly skeleton = SKELETON;

  /** Paramètres de requête, liés par le routeur. */
  readonly types = input<string | null>(null);
  readonly ptb = input<string | null>(null);

  private readonly defaultShowPtb = computed(() => this.preferences.current().showPtb);
  protected readonly selectedTypes = linkedSignal<readonly LivePatchType[]>(
    () => parseTypeFilter(this.types()),
    { equal: sameTypes },
  );
  protected readonly showPtb = linkedSignal(
    () => parsePtbFlag(this.ptb()) ?? this.defaultShowPtb(),
  );

  private readonly resource = rxResource({ stream: () => this.patchesService.list(true) });
  protected readonly view = resourceLoadState(this.resource);
  protected readonly loaded = computed(() => loadedOf(this.view()));
  protected readonly error = computed(() => errorOf(this.view()));

  private readonly patches = computed(() => sortNewestFirst(this.loaded()?.data.patches ?? []));
  protected readonly hasPatches = computed(() => this.patches().length > 0);
  protected readonly visible = computed(() =>
    filterTimeline(this.patches(), { types: this.selectedTypes(), showPtb: this.showPtb() }),
  );
  protected readonly journal = computed(() =>
    buildJournal(this.visible(), this.preferences.current().lastPlayed),
  );

  protected readonly typeOptions = computed<FilterOption[]>(() =>
    LIVE_PATCH_TYPES.map((type) => ({
      key: type,
      label: this.labels.patchType(type),
      picto: PATCH_TYPE_PICTO[type],
    })),
  );
  protected readonly countSuffix = computed(() => {
    if (!this.showPtb()) {
      return this.m().ptbHidden;
    }
    const ptbCount = this.visible().filter(isPtb).length;
    return ptbCount === 0 ? null : this.m().ptbIncluded(this.format.number(ptbCount));
  });
  protected readonly filtersActive = computed(
    () => this.selectedTypes().length > 0 || this.showPtb() !== this.defaultShowPtb(),
  );

  private pendingRefresher: RefresherCustomEvent['target'] | null = null;

  constructor() {
    effect(() => {
      if (!this.resource.isLoading()) {
        untracked(() => this.completeRefresh());
      }
    });
  }

  protected onTypesChange(keys: readonly string[]): void {
    this.selectedTypes.set(keys.filter(isLivePatchType));
    this.syncUrl();
  }

  protected togglePtb(): void {
    this.showPtb.update((shown) => !shown);
    this.syncUrl();
  }

  protected clearFilters(): void {
    this.selectedTypes.set([]);
    this.showPtb.set(this.defaultShowPtb());
    this.syncUrl();
  }

  protected retry(): void {
    this.resource.reload();
  }

  protected refresh(event: RefresherCustomEvent): void {
    this.pendingRefresher = event.target;
    if (!this.resource.reload()) {
      this.completeRefresh();
    }
  }

  private completeRefresh(): void {
    void this.pendingRefresher?.complete();
    this.pendingRefresher = null;
  }

  /** L'URL suit les filtres (retour arrière, partage) sans empiler d'entrée d'historique. */
  private syncUrl(): void {
    const showPtb = this.showPtb();
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: {
        types: serializeTypeFilter(this.selectedTypes()),
        ptb: showPtb === this.defaultShowPtb() ? null : showPtb ? '1' : '0',
      },
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });
  }
}
