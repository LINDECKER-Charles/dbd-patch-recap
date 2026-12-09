import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { COMMON_I18N } from '../../../core/i18n/common.i18n';
import { injectMessages } from '../../../core/i18n/i18n';
import { EmptyState } from './etat-vide';

/**
 * Échec de chargement : « {titre} » + aide + « Réessayer » (bouton principal). Le titre est propre à
 * l'écran (« Le récap n'a pas pu être chargé. ») ; l'aide par défaut dit de vérifier la connexion.
 */
@Component({
  selector: 'app-etat-erreur',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmptyState],
  host: { class: 'app-contents' },
  template: `
    <app-etat-vide
      [title]="title()"
      [help]="resolvedHelp()"
      [actionLabel]="m().retry"
      actionVariant="primary"
      [alert]="true"
      (action)="retry.emit()"
    />
  `,
})
export class ErrorState {
  protected readonly m = injectMessages(COMMON_I18N);

  readonly title = input.required<string>();
  readonly help = input<string | null>(null);

  readonly retry = output<void>();

  protected readonly resolvedHelp = computed(() => this.help() ?? this.m().unreachableHelp);
}
