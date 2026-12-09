import { provideHttpClient, withFetch } from '@angular/common/http';
import {
  type ApplicationConfig,
  inject,
  provideBrowserGlobalErrorListeners,
  provideZoneChangeDetection,
} from '@angular/core';
import {
  PreloadAllModules,
  provideRouter,
  RouteReuseStrategy,
  TitleStrategy,
  withComponentInputBinding,
  withNavigationErrorHandler,
  withPreloading,
} from '@angular/router';
import { IonicRouteStrategy, provideIonicAngular, ToastController } from '@ionic/angular';
import { routes } from './app.routes';
import { provideAppConfig } from './core/config/app-config.providers';
import { COMMON_I18N } from './core/i18n/common.i18n';
import { injectMessages } from './core/i18n/i18n';
import { PageTitleStrategy } from './core/navigation/page-title-strategy';
import { NetworkStatus } from './core/network/network-status';

const TOAST_DURATION_MS = 6000;

/**
 * Une navigation qui échoue ne doit pas ignorer le geste : sur le web, un chunk de route jamais
 * préchargé est introuvable hors ligne. Le toast dit pourquoi, hors ligne ou non.
 */
export function notifyNavigationFailure(): void {
  const toasts = inject(ToastController);
  const messages = injectMessages(COMMON_I18N);
  const offline = !inject(NetworkStatus).online();
  void toasts
    .create({
      message: offline ? messages().navigationOffline : messages().navigationFailed,
      duration: TOAST_DURATION_MS,
      position: 'bottom',
      buttons: [{ text: messages().close, role: 'cancel' }],
    })
    .then((toast) => toast.present());
}

const prefersReducedMotion =
  typeof matchMedia === 'function' && matchMedia('(prefers-reduced-motion: reduce)').matches;

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    // zone.js conservé explicitement : Ionic 9 ne garantit pas le mode zoneless, défaut d'Angular 22.
    provideZoneChangeDetection({ eventCoalescing: true }),
    // Ionic ne fournit que la coque ; mode md partout (coins droits, même typographie).
    provideIonicAngular({ mode: 'md', animated: !prefersReducedMotion }),
    // Sans elle, ion-router-outlet détruit et recrée les pages de la pile à chaque navigation.
    { provide: RouteReuseStrategy, useClass: IonicRouteStrategy },
    provideRouter(
      routes,
      withComponentInputBinding(),
      // Les chunks de route sont préchargés en arrière-plan : un onglet jamais visité reste ouvrable hors ligne.
      withPreloading(PreloadAllModules),
      withNavigationErrorHandler(notifyNavigationFailure),
    ),
    { provide: TitleStrategy, useClass: PageTitleStrategy },
    provideHttpClient(withFetch()),
    provideAppConfig(),
  ],
};
