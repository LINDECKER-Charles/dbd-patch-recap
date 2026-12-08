import { inject, Injectable } from '@angular/core';
import { CLOCK } from '../time/clock';
import { KEY_VALUE_BACKEND } from './key-value-backend';

/** Familles d'entrées du cache, chacune avec sa capacité (LRU). */
export type CacheGroup =
  'meta' | 'patches' | 'patch' | 'bugfixes' | 'recap' | 'element' | 'elements';

export const CACHE_CAPACITY: Readonly<Record<CacheGroup, number>> = {
  meta: 1,
  patches: 2,
  patch: 20,
  // Correctifs dépliés dans le récap : leur propre file, pour ne pas évincer les fiches patch.
  bugfixes: 30,
  // Seul le dernier récap est gardé (ADR 0008).
  recap: 1,
  element: 50,
  elements: 13,
};

export interface CacheEntry<T> {
  readonly value: T;
  /** Horodatage ISO de la réponse réseau enregistrée. */
  readonly savedAt: string;
}

interface StoredEntry<T> extends CacheEntry<T> {
  readonly id: string;
}

/**
 * Version de la forme des données enregistrées : à relever à chaque changement incompatible du
 * contrat, pour qu'une donnée d'avant ne soit jamais servie au code d'après. v2 : récap à
 * correctifs résumés, `categories`, `newElements`, raisons d'absence de l'état net. v3 : récap à
 * `facets` et `BugfixSummary.elements` (galerie de filtres). v4 : `BugfixSummary.keys` et
 * `categories` à la place d'`elements` (clés et thème de chaque correctif replié).
 */
const SCHEMA = 'v4';
/** Schémas précédents, purgés au premier accès. */
export const LEGACY_SCHEMAS: readonly string[] = ['v1', 'v2', 'v3'];
const LEGACY_GROUPS: readonly string[] = [
  'meta',
  'patches',
  'patch',
  'bugfixes',
  'recap',
  'element',
  'elements',
];
const LAST_SAVED_KEY = `${SCHEMA}:last-saved`;

/**
 * Cache hors ligne persistant (IndexedDB), une file LRU par famille. Les écritures sont
 * sérialisées : l'index d'une famille n'est jamais lu et réécrit par deux opérations à la fois.
 */
@Injectable({ providedIn: 'root' })
export class OfflineCache {
  private readonly backend = inject(KEY_VALUE_BACKEND);
  private readonly now = inject(CLOCK);
  private queue: Promise<unknown> = this.purgeLegacy();

  /** Lit une entrée et la rafraîchit dans la file LRU. */
  get<T>(group: CacheGroup, id: string): Promise<CacheEntry<T> | undefined> {
    return this.serialize(async () => {
      const entry = await this.backend.get<StoredEntry<T>>(entryKey(group, id));
      if (entry !== undefined) {
        await this.touch(group, id);
      }
      return entry === undefined ? undefined : { value: entry.value, savedAt: entry.savedAt };
    });
  }

  /** Dernière entrée enregistrée d'une famille, quel que soit son identifiant. */
  latest<T>(group: CacheGroup): Promise<(CacheEntry<T> & { id: string }) | undefined> {
    return this.serialize(async () => {
      const [id] = await this.index(group);
      if (id === undefined) {
        return undefined;
      }
      return this.backend.get<StoredEntry<T>>(entryKey(group, id));
    });
  }

  set<T>(group: CacheGroup, id: string, value: T): Promise<CacheEntry<T>> {
    return this.serialize(async () => {
      const entry: StoredEntry<T> = { id, value, savedAt: this.now().toISOString() };
      await this.backend.set(entryKey(group, id), entry);
      await this.touch(group, id);
      await this.backend.set(LAST_SAVED_KEY, entry.savedAt);
      return { value, savedAt: entry.savedAt };
    });
  }

  /** Horodatage de la dernière écriture, toutes familles confondues. */
  lastSavedAt(): Promise<string | null> {
    return this.serialize(async () => (await this.backend.get<string>(LAST_SAVED_KEY)) ?? null);
  }

  /** « Vider les données enregistrées ». */
  clear(): Promise<void> {
    return this.serialize(() => this.backend.clear());
  }

  private async touch(group: CacheGroup, id: string): Promise<void> {
    const ids = [id, ...(await this.index(group)).filter((existing) => existing !== id)];
    const kept = ids.slice(0, CACHE_CAPACITY[group]);
    for (const evicted of ids.slice(CACHE_CAPACITY[group])) {
      await this.backend.delete(entryKey(group, evicted));
    }
    await this.backend.set(indexKey(group), kept);
  }

  private async index(group: CacheGroup): Promise<string[]> {
    return (await this.backend.get<string[]>(indexKey(group))) ?? [];
  }

  /** Supprime les entrées des schémas précédents ; un échec n'empêche pas le cache de servir. */
  private async purgeLegacy(): Promise<void> {
    try {
      for (const schema of LEGACY_SCHEMAS) {
        for (const group of LEGACY_GROUPS) {
          const index = `${schema}:index:${group}`;
          for (const id of (await this.backend.get<string[]>(index)) ?? []) {
            await this.backend.delete(`${schema}:${group}:${id}`);
          }
          await this.backend.delete(index);
        }
        await this.backend.delete(`${schema}:last-saved`);
      }
    } catch (cause) {
      console.warn('Cache hors ligne : purge des anciennes données impossible.', cause);
    }
  }

  private serialize<T>(operation: () => Promise<T>): Promise<T> {
    const result = this.queue.then(operation, operation);
    this.queue = result.catch(() => undefined);
    return result;
  }
}

function entryKey(group: CacheGroup, id: string): string {
  return `${SCHEMA}:${group}:${id}`;
}

function indexKey(group: CacheGroup): string {
  return `${SCHEMA}:index:${group}`;
}
