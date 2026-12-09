import { TestBed } from '@angular/core/testing';
import { firstValueFrom, of, throwError } from 'rxjs';
import { provideTestEnvironment } from '../../../testing/test-providers';
import { ApiError } from '../api/api-error';
import { OfflineCache } from '../storage/offline-cache';
import { CLOCK } from '../time/clock';
import { NetworkFirst } from './network-first';

describe('NetworkFirst', () => {
  let strategy: NetworkFirst;
  let cache: OfflineCache;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        ...provideTestEnvironment(),
        { provide: CLOCK, useValue: () => new Date('2026-12-01T10:00:00Z') },
      ],
    });
    strategy = TestBed.inject(NetworkFirst);
    cache = TestBed.inject(OfflineCache);
  });

  const failing = (status: number, code: ApiError['code']) =>
    throwError(() => new ApiError({ status, code, message: code }));

  it('enregistre puis sert la réponse réseau', async () => {
    const loaded = await firstValueFrom(strategy.load(of({ v: 2 }), 'patch', '10.3.0'));

    expect(loaded).toEqual({
      data: { v: 2 },
      origin: 'network',
      savedAt: '2026-12-01T10:00:00.000Z',
      offline: false,
      error: null,
    });
    expect((await cache.get('patch', '10.3.0'))?.value).toEqual({ v: 2 });
  });

  it('sert le cache, marqué hors ligne, quand l’API est injoignable', async () => {
    await cache.set('patch', '10.3.0', { v: 1 });

    const loaded = await firstValueFrom(
      strategy.load(failing(0, 'network-unavailable'), 'patch', '10.3.0'),
    );

    expect(loaded.origin).toBe('cache');
    expect(loaded.offline).toBe(true);
    expect(loaded.data).toEqual({ v: 1 });
  });

  it('sert le cache sans se dire hors ligne sur une 5xx', async () => {
    await cache.set('patch', '10.3.0', { v: 1 });

    const loaded = await firstValueFrom(
      strategy.load(failing(503, 'unexpected'), 'patch', '10.3.0'),
    );

    expect(loaded.origin).toBe('cache');
    expect(loaded.offline).toBe(false);
    expect(loaded.error?.status).toBe(503);
  });

  it('laisse remonter une 4xx même si le cache répondrait', async () => {
    await cache.set('patch', '10.3.0', { v: 1 });

    await expect(
      firstValueFrom(strategy.load(failing(404, 'not-found'), 'patch', '10.3.0')),
    ).rejects.toMatchObject({ code: 'not-found' });
  });

  it('remonte l’échec réseau quand rien n’est enregistré', async () => {
    await expect(
      firstValueFrom(strategy.load(failing(0, 'network-unavailable'), 'patch', 'absent')),
    ).rejects.toMatchObject({ isNetworkFailure: true });
  });
});
