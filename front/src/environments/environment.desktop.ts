import type { AppEnvironment } from './environment.model';

/**
 * Application de bureau (Tauri), configuration `desktop` d'angular.json. Ces valeurs visent la
 * pile locale (`docker compose up`) pour `npm run desktop:build` ; la CI réécrit ce fichier avec
 * l'origine publique du canal livré (scripts/desktop/bureau.py). L'API est jointe par le relais
 * du site, qui sert aussi /media.
 */
export const environment = {
  production: true,
  config: {
    apiUrl: 'http://localhost:4310',
    siteUrl: 'http://localhost:4310',
    environment: 'development',
    umamiWebsiteId: '',
  },
} satisfies AppEnvironment;
