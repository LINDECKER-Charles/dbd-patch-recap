import { inject, Injectable } from '@angular/core';
import { defer, type Observable } from 'rxjs';
import { ApiClient } from '../api/api-client';
import { ApiRoutes } from '../api/api-routes';
import type { Recap } from '../api/contract';
import { type CacheEntry, OfflineCache } from '../storage/offline-cache';
import { recapParams, recapQueryId, type RecapQuery } from './interval-query';
import { type Loaded, NetworkFirst } from './network-first';

@Injectable({ providedIn: 'root' })
export class RecapService {
  private readonly api = inject(ApiClient);
  private readonly loader = inject(NetworkFirst);
  private readonly cache = inject(OfflineCache);

  /**
   * Récap complet d'un intervalle, filtré ensuite côté client (ADR 0008). Seul le dernier récap
   * est conservé hors ligne : sans réseau, l'écran sert `latest()`, quelle que soit sa période.
   */
  load(query: RecapQuery): Observable<Loaded<Recap>> {
    return defer(() =>
      this.loader.load(
        this.api.get<Recap>(ApiRoutes.recap, recapParams(query)),
        'recap',
        recapQueryId(query),
      ),
    );
  }

  /** Dernier récap enregistré sur l'appareil, quelle que soit sa période ; `id` : recapQueryId. */
  latest(): Promise<(CacheEntry<Recap> & { id: string }) | undefined> {
    return this.cache.latest<Recap>('recap');
  }
}
