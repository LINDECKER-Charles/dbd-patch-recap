import type { AppEnvironment } from './environment.model';

/**
 * Application Android (Capacitor), configuration `mobile` d'angular.json. Ces valeurs visent la
 * pile locale (`docker compose up`) depuis l'émulateur, dont 10.0.2.2 est l'hôte, avec
 * `CAP_ENV=local npx cap sync` (schéma http). La CI réécrit ce fichier avec l'origine publique du
 * canal livré (scripts/mobile/apk.py). L'API est jointe par le relais du site, qui sert aussi
 * /media.
 */
export const environment = {
  production: true,
  config: {
    apiUrl: 'http://10.0.2.2:4310',
    siteUrl: 'http://10.0.2.2:4310',
    environment: 'development',
    umamiWebsiteId: '',
  },
} satisfies AppEnvironment;
