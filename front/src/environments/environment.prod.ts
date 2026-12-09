import type { AppEnvironment } from './environment.model';

/**
 * Repli de production. Sur le web, /config.json (écrit par le conteneur nginx) fait foi. Les apps
 * empaquetées ont leur propre environnement : environment.mobile.ts (Capacitor, configuration
 * `mobile`) et environment.desktop.ts (Tauri, configuration `desktop`).
 */
export const environment = {
  production: true,
  config: {
    apiUrl: '',
    siteUrl: '',
    environment: 'production',
    umamiWebsiteId: '',
  },
} satisfies AppEnvironment;
