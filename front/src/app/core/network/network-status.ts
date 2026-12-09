import { DOCUMENT } from '@angular/common';
import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';

/**
 * État du réseau vu par l'application.
 *
 * `navigator.onLine === false` est fiable ; `true` ne promet pas que l'API réponde. On combine
 * donc l'état du navigateur et le dernier verdict de l'API : une requête qui n'a jamais abouti
 * (statut 0, délai dépassé) rend l'app hors ligne ; toute réponse HTTP, 5xx comprise, prouve que
 * le réseau passe. Une erreur serveur n'est jamais présentée comme une coupure.
 */
@Injectable({ providedIn: 'root' })
export class NetworkStatus {
  private readonly browserOnline = signal(true);
  private readonly apiUnreachable = signal(false);

  readonly online = computed(() => this.browserOnline() && !this.apiUnreachable());

  constructor() {
    const window = inject(DOCUMENT).defaultView;
    if (!window) {
      return;
    }
    this.browserOnline.set(window.navigator.onLine !== false);
    const onOnline = () => {
      this.browserOnline.set(true);
      this.apiUnreachable.set(false);
    };
    const onOffline = () => this.browserOnline.set(false);
    window.addEventListener('online', onOnline);
    window.addEventListener('offline', onOffline);
    inject(DestroyRef).onDestroy(() => {
      window.removeEventListener('online', onOnline);
      window.removeEventListener('offline', onOffline);
    });
  }

  /** Une réponse HTTP est arrivée, quel que soit son statut. */
  reportReachable(): void {
    this.apiUnreachable.set(false);
  }

  /** La requête n'a jamais atteint l'API. */
  reportUnreachable(): void {
    this.apiUnreachable.set(true);
  }
}
