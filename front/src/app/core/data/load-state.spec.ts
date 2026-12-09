import { firstValueFrom, of, throwError, toArray } from 'rxjs';
import { ApiError } from '../api/api-error';
import type { Loaded } from './network-first';
import { toLoadState } from './load-state';

const fresh: Loaded<number> = {
  data: 2,
  origin: 'network',
  savedAt: '2026-12-01T10:00:00Z',
  offline: false,
  error: null,
};
const unreachable = new ApiError({ status: 0, code: 'network-unavailable', message: 'offline' });

describe('toLoadState', () => {
  it('passe par le chargement puis rend la donnée', async () => {
    const states = await firstValueFrom(toLoadState(of(fresh)).pipe(toArray()));

    expect(states).toEqual([{ status: 'loading' }, { status: 'ready', loaded: fresh }]);
  });

  it('API injoignable : sert la dernière donnée enregistrée, marquée hors ligne', async () => {
    const states = await firstValueFrom(
      toLoadState(
        throwError(() => unreachable),
        () =>
          Promise.resolve({ id: '2026-06-01..latest', value: 1, savedAt: '2026-11-30T08:00:00Z' }),
      ).pipe(toArray()),
    );

    expect(states.at(-1)).toEqual({
      status: 'ready',
      substituteId: '2026-06-01..latest',
      loaded: {
        data: 1,
        origin: 'cache',
        savedAt: '2026-11-30T08:00:00Z',
        offline: true,
        error: unreachable,
      },
    });
  });

  it('rend l’erreur quand rien n’est enregistré ou que l’API a répondu', async () => {
    const offline = await firstValueFrom(
      toLoadState(
        throwError(() => unreachable),
        () => Promise.resolve(undefined),
      ).pipe(toArray()),
    );
    expect(offline.at(-1)).toEqual({ status: 'error', error: unreachable });

    const invalid = new ApiError({ status: 400, code: 'invalid-interval', message: 'ko' });
    let fallbackCalls = 0;
    const rejected = await firstValueFrom(
      toLoadState(
        throwError(() => invalid),
        () => {
          fallbackCalls++;
          return Promise.resolve({ id: 'x', value: 1, savedAt: '' });
        },
      ).pipe(toArray()),
    );
    expect(rejected.at(-1)).toEqual({ status: 'error', error: invalid });
    expect(fallbackCalls).toBe(0);
  });
});
