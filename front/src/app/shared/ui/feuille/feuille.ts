import { NgTemplateOutlet } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  input,
  output,
  type TemplateRef,
  viewChild,
} from '@angular/core';
import { IonContent, IonFooter, IonModal } from '@ionic/angular';
import { COMMON_I18N } from '../../../core/i18n/common.i18n';
import { injectMessages } from '../../../core/i18n/i18n';
import { Glyph } from '../icone/icone';

/**
 * Feuille du bas (`ion-modal` en paliers) : titre h2 et bouton « Fermer ». Le dialogue est nommé
 * par `aria-label` : `ion-modal` ne reporte que `aria-label` et `role` sur son élément
 * `role="dialog"` (shadow DOM, où un `aria-labelledby` ne résoudrait pas). Ionic piège puis
 * restaure le focus, Échap ferme. Le contenu projeté n'est créé par l'appelant que feuille ouverte.
 * Un `footer` reste fixé sous le contenu qui défile : l'action principale de la feuille y vit.
 */
@Component({
  selector: 'app-feuille',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [NgTemplateOutlet, IonModal, IonContent, IonFooter, Glyph],
  host: { class: 'app-contents' },
  template: `
    <ion-modal
      [isOpen]="open()"
      [breakpoints]="breakpoints()"
      [initialBreakpoint]="initialBreakpoint()"
      [class.app-feuille--pleine]="full()"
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
        @if (footer(); as footer) {
          <ion-footer class="app-feuille__pied">
            <ng-container [ngTemplateOutlet]="footer" />
          </ion-footer>
        }
      </ng-template>
    </ion-modal>
  `,
  styles: `
    /* Grand écran : la colonne de lecture entière (galerie à 10 colonnes), pas les 600 px d'Ionic. */
    ion-modal.app-feuille--pleine {
      --width: min(100%, calc(var(--largeur-lecture) + 2 * var(--espace-4)));
    }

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

    .app-feuille__pied {
      display: flex;
      flex-wrap: wrap;
      justify-content: flex-end;
      gap: var(--espace-2);
      box-sizing: border-box;
      padding: var(--espace-3) var(--espace-4)
        calc(var(--espace-3) + var(--ion-safe-area-bottom, 0px));
      border-top: 1px solid var(--surface-haute);
      background: var(--fond);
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
  private readonly modal = viewChild(IonModal);

  readonly open = input(false);
  readonly title = input.required<string>();
  /**
   * Pleine hauteur, sans palier intermédiaire : un contenu long (galerie) se lit en entier et le
   * pied reste à l'écran, qu'un palier à 75 % pousserait sous le bord.
   */
  readonly full = input(false);
  readonly footer = input<TemplateRef<unknown> | null>(null);

  protected readonly breakpoints = computed(() => (this.full() ? [0, 1] : [0, 0.75, 1]));
  protected readonly initialBreakpoint = computed(() => (this.full() ? 1 : 0.75));

  /** La feuille est fermée (geste, bouton, Échap) : l'appelant remet `open` à faux. */
  readonly closed = output<void>();

  protected dismiss(): void {
    void this.modal()?.dismiss();
  }
}
