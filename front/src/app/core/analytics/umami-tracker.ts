import { DOCUMENT } from '@angular/common';
import { inject, Injectable } from '@angular/core';
import type { AppConfig } from '../config/app-config';
import { isPackagedShell } from '../platform/packaged-shell';

/** Servi sous la même origine que le site (relais de l'edge) : la CSP 'self' le couvre. */
export const UMAMI_SCRIPT_PATH = '/u/script.js';

/**
 * Mesure d'audience Umami : injectée seulement dans un navigateur (jamais sous Capacitor ni
 * Tauri, dont l'origine n'est pas le site) et seulement si un identifiant de site est configuré.
 * Les URL partent sans requête ni fragment : `debut` (date de dernière partie) et `q`
 * (recherche) restent sur l'appareil.
 */
@Injectable({ providedIn: 'root' })
export class UmamiTracker {
  private readonly document = inject(DOCUMENT);

  install(config: AppConfig, packaged = isPackagedShell()): boolean {
    if (packaged || config.umamiWebsiteId === '' || this.isInstalled()) {
      return false;
    }
    const script = this.document.createElement('script');
    script.defer = true;
    script.src = UMAMI_SCRIPT_PATH;
    script.dataset['websiteId'] = config.umamiWebsiteId;
    script.dataset['excludeSearch'] = 'true';
    script.dataset['excludeHash'] = 'true';
    this.document.head.appendChild(script);
    return true;
  }

  private isInstalled(): boolean {
    return this.document.head.querySelector(`script[src="${UMAMI_SCRIPT_PATH}"]`) !== null;
  }
}
