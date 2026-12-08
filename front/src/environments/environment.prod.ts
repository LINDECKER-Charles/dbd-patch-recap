import type { AppEnvironment } from './environment.model';

/**
 * Repli de production. Sur le web, /config.json (écrit par le conteneur nginx) fait foi. Une app
 * empaquetée doit être construite avec l'URL publique de l'API : la renseigner ici avant `cap sync`.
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
