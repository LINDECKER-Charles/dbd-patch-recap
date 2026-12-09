import { InjectionToken } from '@angular/core';
import { clear, createStore, del, get, set, type UseStore } from 'idb-keyval';

/** Stockage clé-valeur asynchrone du cache hors ligne. */
export interface KeyValueBackend {
  get<T>(key: string): Promise<T | undefined>;
  set(key: string, value: unknown): Promise<void>;
  delete(key: string): Promise<void>;
  clear(): Promise<void>;
}

export class MemoryBackend implements KeyValueBackend {
  private readonly entries = new Map<string, unknown>();

  async get<T>(key: string): Promise<T | undefined> {
    return this.entries.get(key) as T | undefined;
  }

  async set(key: string, value: unknown): Promise<void> {
    this.entries.set(key, structuredClone(value));
  }

  async delete(key: string): Promise<void> {
    this.entries.delete(key);
  }

  async clear(): Promise<void> {
    this.entries.clear();
  }
}

/**
 * IndexedDB par idb-keyval. Au premier échec (navigation privée, quota, WebView restreinte), il
 * bascule définitivement sur la mémoire : l'app perd la lecture hors ligne, pas son fonctionnement.
 */
export class IdbBackend implements KeyValueBackend {
  private readonly fallback = new MemoryBackend();
  private store: UseStore | null;

  constructor(databaseName = 'dbd-recap', storeName = 'offline') {
    this.store = typeof indexedDB === 'undefined' ? null : createStore(databaseName, storeName);
  }

  get<T>(key: string): Promise<T | undefined> {
    return this.attempt(
      (store) => get<T>(key, store),
      () => this.fallback.get<T>(key),
    );
  }

  set(key: string, value: unknown): Promise<void> {
    return this.attempt(
      (store) => set(key, value, store),
      () => this.fallback.set(key, value),
    );
  }

  delete(key: string): Promise<void> {
    return this.attempt(
      (store) => del(key, store),
      () => this.fallback.delete(key),
    );
  }

  clear(): Promise<void> {
    return this.attempt(
      (store) => clear(store),
      () => this.fallback.clear(),
    );
  }

  private async attempt<T>(
    operation: (store: UseStore) => Promise<T>,
    fallback: () => Promise<T>,
  ): Promise<T> {
    if (this.store === null) {
      return fallback();
    }
    try {
      return await operation(this.store);
    } catch (cause) {
      console.warn('IndexedDB indisponible, cache hors ligne en mémoire.', cause);
      this.store = null;
      return fallback();
    }
  }
}

export const KEY_VALUE_BACKEND = new InjectionToken<KeyValueBackend>('KEY_VALUE_BACKEND', {
  providedIn: 'root',
  factory: () => new IdbBackend(),
});
