import { Injectable } from '@angular/core';

const PREFIX = 'dbdrecap.';

/**
 * localStorage protégé : navigation privée, quota ou stockage bloqué retombent sur une mémoire de
 * session plutôt que de casser l'app. Les valeurs sont du JSON ; la validation reste à l'appelant.
 */
@Injectable({ providedIn: 'root' })
export class DeviceStorage {
  private readonly memory = new Map<string, string>();

  read(key: string): unknown {
    const raw =
      this.withStorage((storage) => storage.getItem(PREFIX + key), null) ??
      this.memory.get(key) ??
      null;
    if (raw === null) {
      return null;
    }
    try {
      return JSON.parse(raw) as unknown;
    } catch {
      return null;
    }
  }

  write(key: string, value: unknown): void {
    const raw = JSON.stringify(value);
    this.memory.set(key, raw);
    this.withStorage((storage) => storage.setItem(PREFIX + key, raw), undefined);
  }

  remove(key: string): void {
    this.memory.delete(key);
    this.withStorage((storage) => storage.removeItem(PREFIX + key), undefined);
  }

  private withStorage<T>(action: (storage: Storage) => T, fallback: T): T {
    try {
      return action(globalThis.localStorage);
    } catch {
      return fallback;
    }
  }
}
