import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { catchError, Observable, tap, throwError, timeout } from 'rxjs';
import { APP_CONFIG } from '../config/app-config';
import { NetworkStatus } from '../network/network-status';
import type { ApiError } from './api-error';
import { toApiError } from './api-error-mapper';

/** Paramètres de requête ; `undefined` et `null` sont omis. */
export type QueryParams = Readonly<Record<string, string | number | boolean | null | undefined>>;

/** Délai d'une lecture, en millisecondes. */
export const REQUEST_TIMEOUT_MS = 20_000;

/**
 * Point de passage unique vers l'API : préfixe `apiUrl`, délai, conversion de tout échec en
 * `ApiError`, et verdict réseau pour `NetworkStatus`. Les services n'injectent jamais `HttpClient`.
 */
@Injectable({ providedIn: 'root' })
export class ApiClient {
  private readonly http = inject(HttpClient);
  private readonly config = inject(APP_CONFIG);
  private readonly network = inject(NetworkStatus);

  get<T>(path: string, query?: QueryParams): Observable<T> {
    return this.http.get<T>(this.url(path), { params: toHttpParams(query) }).pipe(
      timeout(REQUEST_TIMEOUT_MS),
      tap(() => this.network.reportReachable()),
      catchError((cause: unknown) => throwError(() => this.report(toApiError(cause)))),
    );
  }

  /** URL absolue d'une ressource servie par l'API ou le relais (`/api/…`, `/media/…`). */
  url(path: string): string {
    return `${this.config.apiUrl}${path}`;
  }

  private report(error: ApiError): ApiError {
    if (error.isNetworkFailure) {
      this.network.reportUnreachable();
    } else if (error.status > 0) {
      this.network.reportReachable();
    }
    return error;
  }
}

function toHttpParams(query?: QueryParams): HttpParams | undefined {
  if (query === undefined) {
    return undefined;
  }
  return Object.entries(query).reduce(
    (params, [key, value]) =>
      value === undefined || value === null ? params : params.set(key, String(value)),
    new HttpParams(),
  );
}
