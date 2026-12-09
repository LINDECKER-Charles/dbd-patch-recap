import { ChangeDetectionStrategy, Component } from '@angular/core';
import { IonLabel, IonTabBar, IonTabButton, IonTabs } from '@ionic/angular';
import { COMMON_I18N } from '../core/i18n/common.i18n';
import { injectMessages } from '../core/i18n/i18n';
import { Glyph } from '../shared/ui/icone/icone';

/** Coque à onglets : Récap, Chronologie, Recherche, barre en bas (charte). */
@Component({
  selector: 'app-tabs-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [IonTabs, IonTabBar, IonTabButton, IonLabel, Glyph],
  template: `
    <ion-tabs>
      <ion-tab-bar slot="bottom" [attr.aria-label]="m().tabsLabel">
        <ion-tab-button tab="recap">
          <app-icone name="recap" />
          <ion-label>{{ m().navRecap }}</ion-label>
        </ion-tab-button>
        <ion-tab-button tab="chronologie">
          <app-icone name="chrono" />
          <ion-label>{{ m().navTimeline }}</ion-label>
        </ion-tab-button>
        <ion-tab-button tab="recherche">
          <app-icone name="loupe" />
          <ion-label>{{ m().navSearch }}</ion-label>
        </ion-tab-button>
      </ion-tab-bar>
    </ion-tabs>
  `,
})
export class TabsPage {
  protected readonly m = injectMessages(COMMON_I18N);
}
