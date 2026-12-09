import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import type { PatchType } from '../../../core/api/contract';
import { Labels, PATCH_TYPE_MODIFIER } from '../../../core/labels/labels';

/** EtiquettePatch de la charte : type de patch en un mot. Jamais focalisable, jamais un lien. */
@Component({
  selector: 'app-etiquette-patch',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'app-contents' },
  template: `<span [class]="cssClass()">{{ label() }}</span>`,
})
export class PatchTag {
  private readonly labels = inject(Labels);

  readonly type = input.required<PatchType>();

  protected readonly cssClass = computed(
    () => `pr-patch pr-patch--${PATCH_TYPE_MODIFIER[this.type()]}`,
  );
  protected readonly label = computed(() => this.labels.patchType(this.type()));
}
