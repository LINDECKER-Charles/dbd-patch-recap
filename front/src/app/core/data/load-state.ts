import { computed, type Resource, type Signal } from '@angular/core';
import { catchError, from, map, type Observable, of, startWith } from 'rxjs';
import type { ApiError } from '../api/api-error';
import { toApiError } from '../api/api-error-mapper';
import type { CacheEntry } from '../storage/offline-cache';
import type { Loaded } from './network-first';

/** État d'un chargement d'écran : en cours, données (réseau ou cache), ou échec typé. */
export type LoadState<T> =
  | { readonly status: 'loading' }
  | {
      readonly status: 'ready';
      readonly loaded: Loaded<T>;
      /** Identifiant de cache de la donnée servie à la place de la requête (repli `fallback`). */
      readonly substituteId?: string;
    }
  | { readonly status: 'error'; readonly error: ApiError };

/** Donnée d'un état prêt, null sinon. */
export function loadedOf<T>(state: LoadState<T>): Loaded<T> | null {
  return state.status === 'ready' ? state.loaded : null;
}

/** Échec d'un état en erreur, null sinon. */
export function errorOf(state: LoadState<unknown>): ApiError | null {
  return state.status === 'error' ? state.error : null;
}

/**
 * État d'une ressource (`rxResource` sur un service de `core/data`), sans jamais appeler `value()`
 * en erreur (qui lève). Pendant un rechargement, la donnée précédente reste affichée ; une
 * ressource inactive (paramètre de route pas encore lié) compte comme un chargement.
 */
export function resourceLoadState<T>(
  resource: Resource<Loaded<T> | undefined>,
): Signal<LoadState<T>> {
  return computed(() => {
    if (resource.status() === 'error') {
      return { status: 'error', error: toApiError(resource.error()) };
    }
    const loaded = resource.hasValue() ? resource.value() : undefined;
    return loaded === undefined ? { status: 'loading' } : { status: 'ready', loaded };
  });
}

/**
 * Branche un chargement `NetworkFirst` sur un état d'écran. API injoignable sans cache pour cette
 * requête : `fallback` (dernière donnée enregistrée, quelle qu'en soit la requête) est servie,
 * marquée hors ligne, avec son identifiant (`substituteId`) pour que l'écran s'aligne sur elle ;
 * sinon l'erreur devient l'état. Pour un chargement sans repli, préférer `resourceLoadState`.
 */
export function toLoadState<T>(
  request: Observable<Loaded<T>>,
  fallback?: () => Promise<(CacheEntry<T> & { id: string }) | undefined>,
): Observable<LoadState<T>> {
  return request.pipe(
    map((loaded): LoadState<T> => ({ status: 'ready', loaded })),
    catchError((cause: unknown) => {
      const error = toApiError(cause);
      if (!error.isNetworkFailure || fallback === undefined) {
        return of<LoadState<T>>({ status: 'error', error });
      }
      return from(fallback().catch(() => undefined)).pipe(
        map((entry): LoadState<T> =>
          entry === undefined
            ? { status: 'error', error }
            : {
                status: 'ready',
                substituteId: entry.id,
                loaded: {
                  data: entry.value,
                  origin: 'cache',
                  savedAt: entry.savedAt,
                  offline: true,
                  error,
                },
              },
        ),
      );
    }),
    startWith<LoadState<T>>({ status: 'loading' }),
  );
}
