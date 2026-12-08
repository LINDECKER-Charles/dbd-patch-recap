import { inject, Injectable } from '@angular/core';
import type { Observable } from 'rxjs';
import { ApiClient } from '../api/api-client';
import { ApiRoutes } from '../api/api-routes';
import type { BugfixGroup, PatchDetail, PatchList } from '../api/contract';
import { type Loaded, NetworkFirst } from './network-first';

@Injectable({ providedIn: 'root' })
export class PatchesService {
  private readonly api = inject(ApiClient);
  private readonly loader = inject(NetworkFirst);

  /** Tous les patchs, du plus récent au plus ancien (pas de pagination côté API). */
  list(includePtb = false): Observable<Loaded<PatchList>> {
    return this.loader.load(
      this.api.get<PatchList>(ApiRoutes.patches, { includePtb }),
      'patches',
      includePtb ? 'with-ptb' : 'live',
    );
  }

  /** 404 `not-found` pour un identifiant inconnu. */
  detail(id: string): Observable<Loaded<PatchDetail>> {
    return this.loader.load(this.api.get<PatchDetail>(ApiRoutes.patch(id)), 'patch', id);
  }

  /** Correctifs d'un patch, chargés à l'ouverture de leur groupe du récap ; 404 `not-found`. */
  bugfixes(id: string): Observable<Loaded<BugfixGroup>> {
    return this.loader.load(this.api.get<BugfixGroup>(ApiRoutes.patchBugfixes(id)), 'bugfixes', id);
  }
}
