import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { Button, type ButtonVariant } from '../bouton/bouton';

/**
 * État vide ou d'échec (`app-vide`) : un titre, une aide facultative, une action facultative.
 * Sert aux résultats vides, aux erreurs et aux 404.
 */
@Component({
  selector: 'app-etat-vide',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button],
  host: { class: 'app-contents' },
  template: `
    <div class="app-vide" [attr.role]="alert() ? 'alert' : null">
      <p class="app-vide__titre">{{ title() }}</p>
      @if (help(); as text) {
        <p class="app-vide__aide">{{ text }}</p>
      }
      @if (actionLabel(); as label) {
        <app-bouton [variant]="actionVariant()" (activated)="action.emit()">{{ label }}</app-bouton>
      }
    </div>
  `,
})
export class EmptyState {
  readonly title = input.required<string>();
  readonly help = input<string | null>(null);
  readonly actionLabel = input<string | null>(null);
  readonly actionVariant = input<ButtonVariant>('secondary');
  /** Annonce immédiate (erreur de chargement). */
  readonly alert = input(false);

  readonly action = output<void>();
}
