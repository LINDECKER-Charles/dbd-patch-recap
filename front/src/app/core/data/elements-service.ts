import { inject, Injectable } from '@angular/core';
import { defer, type Observable } from 'rxjs';
import { ApiClient } from '../api/api-client';
import { ApiRoutes } from '../api/api-routes';
import type { ElementDetail, ElementKind, ElementList, NetState } from '../api/contract';
import { recapParams, recapQueryId, type RecapQuery } from './interval-query';
import { type Loaded, NetworkFirst } from './network-first';

@Injectable({ providedIn: 'root' })
export class ElementsService {
  private readonly api = inject(ApiClient);
  private readonly loader = inject(NetworkFirst);

  /** Éléments d'un type (ou de tous), triés par nom. */
  list(kind?: ElementKind): Observable<Loaded<ElementList>> {
    return this.loader.load(
      this.api.get<ElementList>(ApiRoutes.elements, { kind }),
      'elements',
      kind ?? 'all',
    );
  }

  /** Fiche d'un élément ; un ancien slug est redirigé (301) par l'API vers le slug courant. */
  detail(kind: ElementKind, slug: string): Observable<Loaded<ElementDetail>> {
    return this.loader.load(
      this.api.get<ElementDetail>(ApiRoutes.element(kind, slug)),
      'element',
      `${kind}:${slug}`,
    );
  }

  /** État net d'un élément sur un intervalle (mêmes paramètres que le récap, PTB compris). */
  net(kind: ElementKind, slug: string, query: RecapQuery): Observable<Loaded<NetState>> {
    return defer(() =>
      this.loader.load(
        this.api.get<NetState>(ApiRoutes.elementNet(kind, slug), recapParams(query)),
        'element',
        `net:${kind}:${slug}:${recapQueryId(query)}`,
      ),
    );
  }
}
