import {
  ChangeDetectionStrategy,
  Component,
  computed,
  type ElementRef,
  inject,
  input,
  model,
  viewChildren,
} from '@angular/core';
import { COMMON_I18N } from '../../../core/i18n/common.i18n';
import { injectMessages } from '../../../core/i18n/i18n';
import { Labels } from '../../../core/labels/labels';
import type { RoleFilter } from '../../../core/preferences/preferences';
import { Picto } from '../picto/picto';
import { type PictoName, ROLE_PICTO } from '../picto/pictos';

/** Teinte d'un segment actif : rôle tueur, rôle survivant, ou rouge (« Les deux », segments génériques). */
export type SegmentTone = 'tueur' | 'survivant' | 'tous';

export interface SegmentOption {
  readonly value: string;
  readonly label: string;
  readonly tone: SegmentTone;
  /** Pictogramme décoratif (20 px) avant le libellé. */
  readonly picto?: PictoName;
  /** Langue du libellé quand elle diffère de l'interface (« English » dans le choix de langue). */
  readonly lang?: string;
}

const ROLE_TONES: readonly { value: RoleFilter; tone: SegmentTone }[] = [
  { value: 'killer', tone: 'tueur' },
  { value: 'survivor', tone: 'survivant' },
  { value: 'both', tone: 'tous' },
];

/**
 * SelecteurRole de la charte (`pr-role`), radiogroup à tabindex mobile : seul le segment coché
 * entre dans l'ordre de tabulation, les flèches déplacent et sélectionnent, Début/Fin aussi.
 * Sans `options`, propose Tueurs / Survivants / Les deux ; avec, sert de segment générique.
 */
@Component({
  selector: 'app-selecteur-role',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Picto],
  host: { class: 'app-contents' },
  templateUrl: './selecteur-role.html',
})
export class RoleSelector {
  private readonly labels = inject(Labels);
  private readonly messages = injectMessages(COMMON_I18N);
  private readonly segments = viewChildren<ElementRef<HTMLButtonElement>>('segment');

  readonly value = model<string>('both');
  readonly options = input<readonly SegmentOption[] | null>(null);
  readonly label = input<string | null>(null);

  protected readonly resolvedOptions = computed<readonly SegmentOption[]>(
    () =>
      this.options() ??
      ROLE_TONES.map(({ value, tone }) => ({
        value,
        tone,
        label: this.labels.role(value),
        picto: ROLE_PICTO[value],
      })),
  );
  protected readonly groupLabel = computed(() => this.label() ?? this.messages().roleGroupLabel);

  /** Valeur qui porte le tabindex 0 : la valeur cochée, sinon le premier segment. */
  protected readonly focusValue = computed(() => {
    const options = this.resolvedOptions();
    return options.some((option) => option.value === this.value())
      ? this.value()
      : options[0]?.value;
  });

  protected select(value: string): void {
    this.value.set(value);
  }

  protected onKeydown(event: KeyboardEvent, index: number): void {
    const count = this.resolvedOptions().length;
    const target = nextIndex(event.key, index, count);
    if (target === null) {
      return;
    }
    event.preventDefault();
    this.select(this.resolvedOptions()[target].value);
    this.segments()[target]?.nativeElement.focus();
  }
}

function nextIndex(key: string, index: number, count: number): number | null {
  switch (key) {
    case 'ArrowRight':
    case 'ArrowDown':
      return (index + 1) % count;
    case 'ArrowLeft':
    case 'ArrowUp':
      return (index - 1 + count) % count;
    case 'Home':
      return 0;
    case 'End':
      return count - 1;
    default:
      return null;
  }
}
