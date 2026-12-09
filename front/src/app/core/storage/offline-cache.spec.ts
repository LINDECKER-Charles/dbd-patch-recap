import { TestBed } from '@angular/core/testing';
import { IDBFactory } from 'fake-indexeddb';
import { CLOCK } from '../time/clock';
import {
  IdbBackend,
  KEY_VALUE_BACKEND,
  type KeyValueBackend,
  MemoryBackend,
} from './key-value-backend';
import { CACHE_CAPACITY, LEGACY_SCHEMAS, OfflineCache } from './offline-cache';

describe('OfflineCache', () => {
  let cache: OfflineCache;
  let now: Date;

  beforeEach(() => {
    now = new Date('2026-12-01T10:00:00Z');
    TestBed.configureTestingModule({
      providers: [
        { provide: KEY_VALUE_BACKEND, useFactory: () => new MemoryBackend() },
        { provide: CLOCK, useValue: () => now },
      ],
    });
    cache = TestBed.inject(OfflineCache);
  });

  it('horodate chaque enregistrement', async () => {
    await cache.set('patch', '10.3.0', { id: '10.3.0' });

    expect(await cache.get('patch', '10.3.0')).toEqual({
      value: { id: '10.3.0' },
      savedAt: '2026-12-01T10:00:00.000Z',
    });
    expect(await cache.lastSavedAt()).toBe('2026-12-01T10:00:00.000Z');
    expect(await cache.get('patch', 'inconnu')).toBeUndefined();
  });

  it('ne garde que le dernier récap', async () => {
    await cache.set('recap', 'a', 1);
    now = new Date('2026-12-02T10:00:00Z');
    await cache.set('recap', 'b', 2);

    expect(await cache.get('recap', 'a')).toBeUndefined();
    expect(await cache.latest('recap')).toEqual({
      id: 'b',
      value: 2,
      savedAt: '2026-12-02T10:00:00.000Z',
    });
  });

  it('évince la fiche la moins récemment lue', async () => {
    const capacity = CACHE_CAPACITY.element;
    for (let index = 0; index < capacity; index++) {
      await cache.set('element', `e${index}`, index);
    }
    await cache.get('element', 'e0');
    await cache.set('element', 'nouvelle', capacity);

    expect(await cache.get('element', 'e0')).toBeDefined();
    expect(await cache.get('element', 'e1')).toBeUndefined();
    expect(await cache.get('element', 'nouvelle')).toBeDefined();
  });

  it('sérialise les écritures concurrentes d’une même famille', async () => {
    await Promise.all(['a', 'b', 'c'].map((id) => cache.set('patches', id, id)));

    expect(await cache.get('patches', 'a')).toBeUndefined();
    expect((await cache.get('patches', 'b'))?.value).toBe('b');
    expect((await cache.get('patches', 'c'))?.value).toBe('c');
  });

  it('vide tout', async () => {
    await cache.set('meta', 'meta', {});
    await cache.clear();

    expect(await cache.get('meta', 'meta')).toBeUndefined();
    expect(await cache.lastSavedAt()).toBeNull();
  });
});

describe('OfflineCache, changement de schéma', () => {
  // v2 : récap sans `facets`, qui ferait tomber la galerie hors ligne ; v3 : `BugfixSummary`
  // sans `keys` ni `categories`, qui ferait tomber le compte des correctifs repliés.
  it.each(['v1', 'v2', 'v3'])(
    'ne sert jamais une donnée du schéma %s et la purge',
    async (schema) => {
      const backend = new MemoryBackend();
      await backend.set(`${schema}:index:recap`, ['2026-06-01..latest']);
      await backend.set(`${schema}:recap:2026-06-01..latest`, { id: 'x', value: { ancien: true } });
      await backend.set(`${schema}:last-saved`, '2026-11-01T10:00:00.000Z');
      TestBed.configureTestingModule({
        providers: [
          { provide: KEY_VALUE_BACKEND, useValue: backend },
          { provide: CLOCK, useValue: () => new Date('2026-12-01T10:00:00Z') },
        ],
      });
      const cache = TestBed.inject(OfflineCache);

      expect(await cache.latest('recap')).toBeUndefined();
      expect(await cache.lastSavedAt()).toBeNull();
      expect(await backend.get(`${schema}:recap:2026-06-01..latest`)).toBeUndefined();
      expect(await backend.get(`${schema}:index:recap`)).toBeUndefined();
      expect(await backend.get(`${schema}:last-saved`)).toBeUndefined();
    },
  );

  it('enregistre sous le schéma v4, les précédents étant tous purgés', async () => {
    const backend = new MemoryBackend();
    TestBed.configureTestingModule({
      providers: [{ provide: KEY_VALUE_BACKEND, useValue: backend }],
    });
    const cache = TestBed.inject(OfflineCache);
    await cache.set('recap', '2026-06-01..latest', { bugfixes: [] });

    expect(await backend.get('v4:recap:2026-06-01..latest')).toBeDefined();
    expect(LEGACY_SCHEMAS).toEqual(['v1', 'v2', 'v3']);
  });

  it('garde les correctifs dans leur propre file', async () => {
    TestBed.configureTestingModule({
      providers: [{ provide: KEY_VALUE_BACKEND, useFactory: () => new MemoryBackend() }],
    });
    const cache = TestBed.inject(OfflineCache);
    await cache.set('patch', '10.3.0', 'fiche');
    for (let index = 0; index <= CACHE_CAPACITY.patch; index++) {
      await cache.set('bugfixes', `p${index}`, index);
    }

    expect((await cache.get('patch', '10.3.0'))?.value).toBe('fiche');
  });
});

describe('IdbBackend', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
  });

  it('persiste dans IndexedDB', async () => {
    vi.stubGlobal('indexedDB', new IDBFactory());
    const backend = new IdbBackend('test-db', 'test-store');

    await backend.set('cle', { a: 1 });
    expect(await new IdbBackend('test-db', 'test-store').get('cle')).toEqual({ a: 1 });

    await backend.delete('cle');
    expect(await backend.get('cle')).toBeUndefined();
  });

  it('bascule en mémoire quand IndexedDB refuse', async () => {
    vi.spyOn(console, 'warn').mockImplementation(() => undefined);
    const broken = {
      open: () => {
        throw new DOMException('refusé', 'SecurityError');
      },
    };
    vi.stubGlobal('indexedDB', broken);
    const backend: KeyValueBackend = new IdbBackend('test-db', 'test-store');

    await backend.set('cle', 'valeur');

    expect(await backend.get('cle')).toBe('valeur');
  });
});
