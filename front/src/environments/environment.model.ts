import type { AppConfig } from '../app/core/config/app-config';

/**
 * Valeurs figées au build. Elles ne servent que de repli : sur le web, /config.json les remplace
 * au démarrage ; dans l'app empaquetée (Capacitor, Tauri), il n'y a pas de config.json à lire.
 */
export interface AppEnvironment {
  readonly production: boolean;
  readonly config: AppConfig;
}
