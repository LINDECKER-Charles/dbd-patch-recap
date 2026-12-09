import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IonBackButton, IonButtons, IonHeader, IonTitle, IonToolbar } from '@ionic/angular';
import { COMMON_I18N } from '../../../core/i18n/common.i18n';
import { injectMessages } from '../../../core/i18n/i18n';
import { AppLinks } from '../../../core/navigation/app-links';
import { Glyph } from '../../ui/icone/icone';

/**
 * Barre d'une page (`ion-header`). À poser en premier enfant du gabarit de page, avant
 * `ion-content`. Un seul h1 par écran : `heading` met le titre de barre en h1 (Chronologie,
 * Recherche, Réglages) ; sinon le h1 est dans le contenu (Récap, fiches, patch, état net).
 */
@Component({
  selector: 'app-barre',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [IonHeader, IonToolbar, IonTitle, IonButtons, IonBackButton, RouterLink, Glyph],
  host: { class: 'app-contents' },
  template: `
    <ion-header class="app-barre">
      <ion-toolbar>
        @if (backHref(); as href) {
          <ion-buttons slot="start">
            <ion-back-button [defaultHref]="href" text="" [attr.aria-label]="m().navBack" />
          </ion-buttons>
        }
        <ion-title>
          @if (heading()) {
            <h1 class="app-barre__titre">{{ title() }}</h1>
          } @else {
            <span class="app-barre__titre">{{ title() }}</span>
          }
        </ion-title>
        @if (settings()) {
          <ion-buttons slot="end">
            <a
              class="app-barre__bouton"
              [routerLink]="links.settings().commands"
              [attr.aria-label]="m().navSettings"
            >
              <app-icone name="reglages" />
            </a>
          </ion-buttons>
        }
      </ion-toolbar>
    </ion-header>
  `,
})
export class PageBar {
  protected readonly m = injectMessages(COMMON_I18N);
  protected readonly links = inject(AppLinks);

  readonly title = input.required<string>();
  readonly heading = input(false);
  /** Page poussée : retour vers cette URL si la pile est vide (accès direct, rechargement). */
  readonly backHref = input<string | null>(null);
  /** Accès aux réglages, sur les écrans racine d'onglet. */
  readonly settings = input(false);
}
