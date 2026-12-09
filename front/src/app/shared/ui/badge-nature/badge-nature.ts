import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import type { Nature } from '../../../core/api/contract';
import { Labels, NATURE_MODIFIER } from '../../../core/labels/labels';

/** BadgeNature de la charte : glyphe + mot + couleur, jamais la couleur seule. */
@Component({
  selector: 'app-badge-nature',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'app-contents' },
  templateUrl: './badge-nature.html',
})
export class NatureBadge {
  private readonly labels = inject(Labels);

  readonly nature = input.required<Nature>();

  protected readonly cssClass = computed(
    () => `pr-nature pr-nature--${NATURE_MODIFIER[this.nature()]}`,
  );
  protected readonly label = computed(() => this.labels.nature(this.nature()));
}
