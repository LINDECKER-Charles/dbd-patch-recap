import { ChangeDetectionStrategy, Component, input, output, viewChild } from '@angular/core';
import { IonContent, IonModal } from '@ionic/angular';
import { COMMON_I18N } from '../../../core/i18n/common.i18n';
import { injectMessages } from '../../../core/i18n/i18n';
import { Glyph } from '../icone/icone';

/**
 * Feuille du bas (`ion-modal` en paliers) : titre h2 et bouton « Fermer ». Le dialogue est nommé
 * par `aria-label` : `ion-modal` ne reporte que `aria-label` et `role` sur son élément
 * `role="dialog"` (shadow DOM, où un `aria-labelledby` ne résoudrait pas). Ionic piège puis
 * restaure le focus, Échap ferme. Le contenu projeté n'est créé par l'appelant que feuille ouverte.
 */
@Component({
  selector: 'app-feuille',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [IonModal, IonContent, Glyph],
  host: { class: 'app-contents' },
  template: `
    <ion-modal
      [isOpen]="open()"
      [breakpoints]="breakpoints"
      [initialBreakpoint]="initialBreakpoint"
      [attr.aria-label]="title()"
      (didDismiss)="closed.emit()"
    >
      <ng-template>
        <ion-content>
          <div class="app-feuille">
            <header class="app-feuille__tete">
              <h2 class="app-feuille__titre">{{ title() }}</h2>
              <button class="app-barre__bouton" type="button" (click)="dismiss()">
                <app-icone name="fermer" />
                <span class="sr-only">{{ m().close }}</span>
              </button>
            </header>
            <ng-content />
          </div>
        </ion-content>
      </ng-template>
    </ion-modal>
  `,
  styles: `
    .app-feuille {
      display: grid;
      gap: var(--espace-4);
      padding: var(--espace-4) var(--espace-4) var(--espace-8);
    }

    .app-feuille__tete {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: var(--espace-3);
    }

    .app-feuille__titre {
      margin: 0;
      font: 700 24px/28px var(--font-titre);
      letter-spacing: 0.05em;
      text-transform: uppercase;
    }
  `,
})
export class Sheet {
  protected readonly m = injectMessages(COMMON_I18N);
  protected readonly breakpoints = [0, 0.75, 1];
  protected readonly initialBreakpoint = 0.75;
  private readonly modal = viewChild(IonModal);

  readonly open = input(false);
  readonly title = input.required<string>();

  /** La feuille est fermée (geste, bouton, Échap) : l'appelant remet `open` à faux. */
  readonly closed = output<void>();

  protected dismiss(): void {
    void this.modal()?.dismiss();
  }
}
