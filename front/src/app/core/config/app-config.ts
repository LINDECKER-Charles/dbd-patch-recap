import { InjectionToken } from '@angular/core';

export type DeploymentEnvironment = 'development' | 'staging' | 'production';

/** Configuration d'exécution, servie par /config.json (une image pour staging et prod). */
export interface AppConfig {
  /** Origine de l'API, sans slash final ; vide = même origine que le site. */
  readonly apiUrl: string;
  readonly siteUrl: string;
  readonly environment: DeploymentEnvironment;
  /** UUID du site Umami ; vide = aucune mesure d'audience. */
  readonly umamiWebsiteId: string;
}

/** Seule porte vers la configuration : aucun service ne lit `environment` en dehors du chargeur. */
export const APP_CONFIG = new InjectionToken<AppConfig>('APP_CONFIG');
