import { inject, Injectable, signal } from '@angular/core';
import { type Observable, tap } from 'rxjs';
import { ApiClient } from '../api/api-client';
import { ApiRoutes } from '../api/api-routes';
import type { Meta } from '../api/contract';
import { type Loaded, NetworkFirst } from './network-first';

@Injectable({ providedIn: 'root' })
export class MetaService {
  private readonly api = inject(ApiClient);
  private readonly loader = inject(NetworkFirst);
  private readonly latest = signal<Meta | null>(null);

  /** Dernière méta connue (réseau ou cache), null avant le premier chargement. */
  readonly current = this.latest.asReadonly();

  load(): Observable<Loaded<Meta>> {
    return this.loader
      .load(this.api.get<Meta>(ApiRoutes.meta), 'meta', 'current')
      .pipe(tap((loaded) => this.latest.set(loaded.data)));
  }
}
