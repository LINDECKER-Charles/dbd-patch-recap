import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Glyph, type GlyphName } from '../icone/icone';

export type ButtonVariant = 'primary' | 'secondary' | 'quiet';

const VARIANT_CLASS: Readonly<Record<ButtonVariant, string>> = {
  primary: 'pr-btn--principal',
  secondary: 'pr-btn--secondaire',
  quiet: 'pr-btn--discret',
};

/**
 * Bouton de la charte (`pr-btn`). Une seule variante principale par écran ; libellé à l'infinitif,
 * saisi en casse normale (la capitale vient du style). Pour naviguer, utiliser
 * `<a class="pr-btn pr-btn--…">` directement.
 *
 * `unavailable` garde le bouton focalisable (`aria-disabled`) : dire pourquoi à côté (« Hors ligne »).
 */
@Component({
  selector: 'app-bouton',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Glyph],
  host: { class: 'app-contents' },
  template: `
    <button
      [type]="type()"
      [class]="cssClass()"
      [disabled]="disabled()"
      [attr.aria-disabled]="unavailable() ? 'true' : null"
      [attr.aria-pressed]="pressed()"
      (click)="onClick($event)"
    >
      @if (icon(); as glyph) {
        <app-icone [name]="glyph" />
      }
      <ng-content />
    </button>
  `,
})
export class Button {
  readonly variant = input<ButtonVariant>('secondary');
  readonly type = input<'button' | 'submit'>('button');
  readonly disabled = input(false);
  readonly unavailable = input(false);
  /** Bouton bascule : true/false pose `aria-pressed`, null l'omet. */
  readonly pressed = input<boolean | null>(null);
  readonly icon = input<GlyphName | null>(null);

  /** Émis au clic, jamais quand le bouton est désactivé ou indisponible. */
  readonly activated = output<MouseEvent>();

  protected readonly cssClass = computed(() => `pr-btn ${VARIANT_CLASS[this.variant()]}`);

  protected onClick(event: MouseEvent): void {
    if (this.unavailable()) {
      event.preventDefault();
      event.stopPropagation();
      return;
    }
    this.activated.emit(event);
  }
}
