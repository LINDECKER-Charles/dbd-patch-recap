import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import type { Interval, RecapTotals } from '../../../core/api/contract';
import { Formatter } from '../../../core/format/formatter';
import { COMMON_I18N } from '../../../core/i18n/common.i18n';
import { injectMessages } from '../../../core/i18n/i18n';
import { Glyph } from '../icone/icone';

export type RecapView = 'net' | 'chrono';

interface Fragment {
  readonly count: string;
  readonly noun: string;
}

/**
 * EnTeteRecap de la charte (UC1, F8) : période, bilan de l'intervalle complet (hors filtres) et
 * actions. « Relancer depuis ma dernière partie » est la seule action principale, et seulement
 * quand la période affichée n'est pas celle de la dernière partie.
 */
@Component({
  selector: 'app-en-tete-recap',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Glyph],
  host: { class: 'app-contents' },
  templateUrl: './en-tete-recap.html',
})
export class RecapHeader {
  private readonly format = inject(Formatter);
  protected readonly m = injectMessages(COMMON_I18N);

  readonly interval = input.required<Interval>();
  readonly totals = input.required<RecapTotals>();
  /** La période commence à la date de dernière partie mémorisée. */
  readonly sinceLastGame = input(false);
  readonly view = input<RecapView>('chrono');
  readonly showRelaunch = input(false);
  /** Bascule chronologie / état net : sans objet tant qu'aucun résultat n'est affiché. */
  readonly showViewToggle = input(true);

  readonly changePeriod = output<void>();
  readonly toggleView = output<void>();
  readonly relaunch = output<void>();

  protected readonly legend = computed(() => {
    if (this.sinceLastGame()) {
      return this.m().lastGameLegend;
    }
    const { from, to } = this.interval();
    const range = this.format.range(from, to);
    return this.m().periodLegend(range.start, range.end);
  });
  /** Période close : « depuis » serait faux, le patch suivant n'entrera jamais dans la période. */
  protected readonly emptyLabel = computed(() =>
    this.interval().toIsLatest ? this.m().noPatchSince : this.m().noPatchInPeriod,
  );
  protected readonly title = computed(() => this.format.date(this.interval().from));
  protected readonly fragments = computed<readonly Fragment[]>(() => {
    const totals = this.totals();
    const m = this.m();
    return [
      { value: totals.patches, noun: m.patchNoun(totals.patches) },
      { value: totals.changes, noun: m.changeNoun(totals.changes) },
      { value: totals.perks, noun: m.perkTouchedNoun(totals.perks) },
    ]
      .filter((fragment) => fragment.value > 0)
      .map((fragment) => ({ count: this.format.number(fragment.value), noun: fragment.noun }));
  });
  protected readonly toggleLabel = computed(() =>
    this.view() === 'net' ? this.m().viewTimeline : this.m().viewNet,
  );
}
