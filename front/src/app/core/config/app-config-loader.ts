import { Injectable } from '@angular/core';
import type { AppConfig, DeploymentEnvironment } from './app-config';

const CONFIG_PATH = '/config.json';
const LOAD_TIMEOUT_MS = 5_000;
const ENVIRONMENTS: readonly DeploymentEnvironment[] = ['development', 'staging', 'production'];
const UMAMI_ID = /^[0-9a-f]{8}-[0-9a-f]{4}-[1-8][0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/;

/**
 * Détient la configuration chargée avant l'amorçage. `APP_CONFIG` la lit ; un accès avant le
 * chargement est un bug d'ordre d'initialisation, d'où l'exception plutôt qu'un défaut muet.
 */
@Injectable({ providedIn: 'root' })
export class AppConfigStore {
  private config: AppConfig | null = null;

  get value(): AppConfig {
    if (this.config === null) {
      throw new Error('AppConfig lue avant son chargement.');
    }
    return this.config;
  }

  set(config: AppConfig): void {
    this.config = config;
  }
}

/**
 * Lit /config.json et le valide champ par champ. Tout échec retombe sur `fallback` (valeurs du
 * build) : le démarrage n'est jamais bloqué par une configuration absente ou malformée.
 */
export async function loadAppConfig(
  fallback: AppConfig,
  options: { packaged: boolean; fetchFn?: typeof fetch } = { packaged: false },
): Promise<AppConfig> {
  if (options.packaged) {
    return fallback;
  }
  const fetchFn = options.fetchFn ?? fetch.bind(globalThis);
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), LOAD_TIMEOUT_MS);
  try {
    const response = await fetchFn(CONFIG_PATH, { cache: 'no-store', signal: controller.signal });
    if (!response.ok) {
      throw new Error(`HTTP ${response.status}`);
    }
    return parseAppConfig(await response.json(), fallback);
  } catch (cause) {
    console.warn('config.json illisible, configuration du build utilisée.', cause);
    return fallback;
  } finally {
    clearTimeout(timer);
  }
}

/** Valide un objet config.json ; chaque champ invalide reprend la valeur de repli. */
export function parseAppConfig(raw: unknown, fallback: AppConfig): AppConfig {
  const source = typeof raw === 'object' && raw !== null ? (raw as Record<string, unknown>) : {};
  return {
    apiUrl: readOrigin(source['apiUrl']) ?? fallback.apiUrl,
    siteUrl: readOrigin(source['siteUrl']) ?? fallback.siteUrl,
    environment: ENVIRONMENTS.includes(source['environment'] as DeploymentEnvironment)
      ? (source['environment'] as DeploymentEnvironment)
      : fallback.environment,
    umamiWebsiteId: readUmamiId(source['umamiWebsiteId']) ?? fallback.umamiWebsiteId,
  };
}

/** Vide (même origine) ou URL http(s) absolue, slash final retiré. */
function readOrigin(value: unknown): string | null {
  if (typeof value !== 'string') {
    return null;
  }
  const trimmed = value.trim();
  if (trimmed === '') {
    return '';
  }
  return /^https?:\/\/[^\s"'\\]+$/.test(trimmed) ? trimmed.replace(/\/+$/, '') : null;
}

function readUmamiId(value: unknown): string | null {
  if (typeof value !== 'string') {
    return null;
  }
  return value === '' || UMAMI_ID.test(value) ? value : null;
}
