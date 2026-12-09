import { inject, Injectable, signal } from '@angular/core';
import { DeviceStorage } from '../../core/storage/device-storage';

export const RECENT_SEARCHES_LIMIT = 5;
const STORAGE_KEY = 'recherche.recents.v1';

/**
 * Dernières recherches abouties (au moins un résultat), sur l'appareil seulement, plus récente
 * d'abord, sans doublon.
 */
@Injectable({ providedIn: 'root' })
export class RecentSearches {
  private readonly storage = inject(DeviceStorage);
  private readonly state = signal<readonly string[]>(readRecent(this.storage.read(STORAGE_KEY)));

  readonly items = this.state.asReadonly();

  add(term: string): void {
    const value = term.trim();
    if (value === '') return;
    const key = comparable(value);
    // Une saisie prolongée (« tr », « trap », « trapper ») ne garde que sa forme la plus longue.
    this.save([value, ...this.state().filter((item) => !key.startsWith(comparable(item)))]);
  }

  clear(): void {
    this.state.set([]);
    this.storage.remove(STORAGE_KEY);
  }

  private save(items: readonly string[]): void {
    const kept = items.slice(0, RECENT_SEARCHES_LIMIT);
    this.state.set(kept);
    this.storage.write(STORAGE_KEY, kept);
  }
}

export function readRecent(raw: unknown): readonly string[] {
  if (!Array.isArray(raw)) return [];
  return raw
    .filter((item): item is string => typeof item === 'string' && item.trim() !== '')
    .slice(0, RECENT_SEARCHES_LIMIT);
}

function comparable(value: string): string {
  return value.normalize('NFD').replace(/\p{M}/gu, '').toLocaleLowerCase('en');
}
