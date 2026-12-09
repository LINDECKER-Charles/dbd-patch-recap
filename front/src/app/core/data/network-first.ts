import { inject, Injectable } from '@angular/core';
import { catchError, from, map, type Observable, of, switchMap, throwError } from 'rxjs';
import type { ApiError } from '../api/api-error';
import { toApiError } from '../api/api-error-mapper';
import { type CacheGroup, OfflineCache } from '../storage/offline-cache';
import { CLOCK } from '../time/clock';

export type DataOrigin = 'network' | 'cache';

/** Donnée chargée, avec sa provenance : l'écran en déduit bandeau hors ligne ou erreur. */
export interface Loaded<T> {
  readonly data: T;
  readonly origin: DataOrigin;
  /** Horodatage ISO de la réponse réseau (enregistrement, pour une donnée en cache). */
  readonly savedAt: string;
  /** Servie depuis le cache parce que l'API est injoignable : afficher « Hors ligne ». */
  readonly offline: boolean;
  /** Échec qui a conduit au cache (null pour une donnée réseau). */
  readonly error: ApiError | null;
}

/**
 * Stratégie réseau d'abord, cache hors ligne ensuite (ADR 0008) :
 * - succès : la réponse est enregistrée puis servie ;
 * - API injoignable (statut 0, délai) : cache s'il existe, marqué hors ligne ;
 * - 5xx ou réponse illisible : cache s'il existe, marqué en erreur mais pas hors ligne ;
 * - 4xx : l'erreur remonte telle quelle, le cache ne répond pas à une requête invalide.
 */
@Injectable({ providedIn: 'root' })
export class NetworkFirst {
  private readonly cache = inject(OfflineCache);
  private readonly now = inject(CLOCK);

  load<T>(request: Observable<T>, group: CacheGroup, id: string): Observable<Loaded<T>> {
    return request.pipe(
      catchError((cause: unknown) => this.fallback<T>(toApiError(cause), group, id)),
      switchMap((result) =>
        result instanceof CachedResult ? of(result.loaded) : this.store(result, group, id),
      ),
    );
  }

  private store<T>(value: T, group: CacheGroup, id: string): Observable<Loaded<T>> {
    const savedAt = this.now().toISOString();
    return from(
      this.cache.set(group, id, value).catch((cause: unknown) => {
        console.warn('Cache hors ligne : écriture impossible.', cause);
        return { value, savedAt };
      }),
    ).pipe(
      map((entry) => ({
        data: value,
        origin: 'network',
        savedAt: entry.savedAt,
        offline: false,
        error: null,
      })),
    );
  }

  private fallback<T>(error: ApiError, group: CacheGroup, id: string): Observable<CachedResult<T>> {
    if (error.status >= 400 && error.status < 500) {
      return throwError(() => error);
    }
    return from(this.cache.get<T>(group, id).catch(() => undefined)).pipe(
      switchMap((entry) =>
        entry === undefined
          ? throwError(() => error)
          : of(
              new CachedResult<T>({
                data: entry.value,
                origin: 'cache',
                savedAt: entry.savedAt,
                offline: error.isNetworkFailure,
                error,
              }),
            ),
      ),
    );
  }
}

/** Marque une valeur venue du cache dans le flux, sans confusion possible avec une réponse. */
class CachedResult<T> {
  constructor(readonly loaded: Loaded<T>) {}
}
