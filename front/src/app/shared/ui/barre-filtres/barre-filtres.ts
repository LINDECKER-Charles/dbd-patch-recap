import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  model,
  output,
  signal,
  untracked,
} from '@angular/core';
import { Formatter } from '../../../core/format/formatter';
import { COMMON_I18N } from '../../../core/i18n/common.i18n';
import { injectMessages } from '../../../core/i18n/i18n';
import { Picto } from '../picto/picto';
import { ALL_PICTO, type PictoName } from '../picto/pictos';
import { toggleFilter } from './filter-selection';

export interface FilterOption {
  readonly key: string;
  readonly label: string;
  /** Pictogramme décoratif avant le libellé. */
  readonly picto: PictoName;
}

interface Announcement {
  readonly count: string;
  readonly noun: string;
  readonly suffix: string | null;
}

function sameAnnouncement(a: Announcement | null, b: Announcement | null): boolean {
  return (
    a === b ||
    (a !== null && b !== null && a.count === b.count && a.noun === b.noun && a.suffix === b.suffix)
  );
}

/** Délai avant d'annoncer un nouveau compte aux lecteurs d'écran. */
export const COUNT_ANNOUNCE_DELAY_MS = 300;

let nextId = 0;

/**
 * BarreFiltres de la charte (F4) : un groupe de puces en biseau (« Toutes » + options, multi-
 * sélection), et, si `count` est fourni, le pied avec le compte `aria-live` et « Tout effacer ».
 * La région live existe dès le premier rendu et n'est mise à jour qu'après 300 ms de calme.
 * Les boutons propres à l'écran (« Afficher les PTB ») se projettent dans le pied.
 */
@Component({
  selector: 'app-barre-filtres',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Picto],
  host: { class: 'app-contents' },
  templateUrl: './barre-filtres.html',
})
export class FilterBar {
  private readonly format = inject(Formatter);
  protected readonly m = injectMessages(COMMON_I18N);
  protected readonly allPicto = ALL_PICTO;
  protected readonly labelId = `app-filtres-${++nextId}`;

  readonly label = input.required<string>();
  readonly options = input.required<readonly FilterOption[]>();
  readonly selected = model<readonly string[]>([]);
  readonly allLabel = input<string | null>(null);
  /** null : pas de pied (groupe secondaire d'une barre à plusieurs rangées). */
  readonly count = input<number | null>(null);
  /** Nom accordé au compte (« changements », « patchs »), fourni par l'écran. */
  readonly countNoun = input('');
  readonly countSuffix = input<string | null>(null);
  /** Affiche « Tout effacer » dans le pied (au moins un filtre actif, tous groupes confondus). */
  readonly clearable = input(false);

  readonly cleared = output<void>();

  protected readonly allSelected = computed(() => this.selected().length === 0);
  protected readonly resolvedAllLabel = computed(() => this.allLabel() ?? this.m().allFilters);
  protected readonly announced = signal<Announcement | null>(null, { equal: sameAnnouncement });

  constructor() {
    effect((onCleanup) => {
      const count = this.count();
      const next =
        count === null
          ? null
          : {
              count: this.format.number(count),
              noun: this.countNoun(),
              suffix: this.countSuffix(),
            };
      const current = untracked(this.announced);
      if (current === null || next === null) {
        this.announced.set(next);
        return;
      }
      if (sameAnnouncement(current, next)) {
        return;
      }
      const timer = setTimeout(() => this.announced.set(next), COUNT_ANNOUNCE_DELAY_MS);
      onCleanup(() => clearTimeout(timer));
    });
  }

  protected isSelected(key: string): boolean {
    return this.selected().includes(key);
  }

  protected selectAll(): void {
    this.selected.set([]);
  }

  protected toggle(key: string): void {
    this.selected.set(
      toggleFilter(
        this.selected(),
        key,
        this.options().map((option) => option.key),
      ),
    );
  }

  /** La rangée défile sans barre visible : la puce focalisée au clavier est ramenée en vue. */
  protected reveal(event: FocusEvent): void {
    (event.target as HTMLElement | null)?.scrollIntoView?.({ block: 'nearest', inline: 'nearest' });
  }
}
