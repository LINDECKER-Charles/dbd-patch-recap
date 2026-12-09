import { inject, Injectable, signal } from '@angular/core';
import type { Role } from '../api/contract';
import { isCivilDate } from '../format/format';
import { DeviceStorage } from '../storage/device-storage';

export type Language = 'fr' | 'en';
export const LANGUAGES: readonly Language[] = ['fr', 'en'];

/** Filtre de rôle : un rôle, ou les deux. */
export type RoleFilter = Role | 'both';

export interface DevicePreferences {
  /** Date de dernière partie, `YYYY-MM-DD` (F8). */
  readonly lastPlayed: string | null;
  /** null : suivre la langue du navigateur. */
  readonly language: Language | null;
  readonly preferredRole: RoleFilter;
  readonly showPtb: boolean;
}

export const DEFAULT_PREFERENCES: DevicePreferences = {
  lastPlayed: null,
  language: null,
  preferredRole: 'both',
  showPtb: false,
};

const STORAGE_KEY = 'preferences.v1';

/**
 * Préférences de l'appareil. Aucune donnée ne quitte l'appareil (pas de compte au MVP). Une valeur
 * stockée invalide est ignorée champ par champ, jamais propagée.
 */
@Injectable({ providedIn: 'root' })
export class Preferences {
  private readonly storage = inject(DeviceStorage);
  private readonly state = signal<DevicePreferences>(
    readPreferences(this.storage.read(STORAGE_KEY)),
  );

  readonly current = this.state.asReadonly();

  setLastPlayed(date: string | null): void {
    if (date !== null && !isCivilDate(date)) {
      throw new Error(`Date de dernière partie invalide : ${date}`);
    }
    this.update({ lastPlayed: date });
  }

  setLanguage(language: Language | null): void {
    this.update({ language });
  }

  setPreferredRole(preferredRole: RoleFilter): void {
    this.update({ preferredRole });
  }

  setShowPtb(showPtb: boolean): void {
    this.update({ showPtb });
  }

  private update(patch: Partial<DevicePreferences>): void {
    this.state.update((current) => ({ ...current, ...patch }));
    this.storage.write(STORAGE_KEY, this.state());
  }
}

export function readPreferences(raw: unknown): DevicePreferences {
  if (typeof raw !== 'object' || raw === null) {
    return DEFAULT_PREFERENCES;
  }
  const source = raw as Record<string, unknown>;
  const lastPlayed = source['lastPlayed'];
  const language = source['language'];
  const role = source['preferredRole'];
  return {
    lastPlayed: isCivilDate(lastPlayed) ? lastPlayed : DEFAULT_PREFERENCES.lastPlayed,
    language: LANGUAGES.includes(language as Language) ? (language as Language) : null,
    preferredRole:
      role === 'killer' || role === 'survivor' || role === 'both'
        ? role
        : DEFAULT_PREFERENCES.preferredRole,
    showPtb:
      typeof source['showPtb'] === 'boolean' ? source['showPtb'] : DEFAULT_PREFERENCES.showPtb,
  };
}
