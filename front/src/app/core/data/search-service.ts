import { inject, Injectable } from '@angular/core';
import { defer, type Observable, throwError } from 'rxjs';
import { ApiClient } from '../api/api-client';
import { ApiError } from '../api/api-error';
import { ApiRoutes } from '../api/api-routes';
import type { SearchResult } from '../api/contract';

export const SEARCH_MIN_LENGTH = 2;
export const SEARCH_MAX_LENGTH = 100;
/** Caractère de contrôle hors blancs (U+0000…) : refusé par l'API. */
const CONTROL_CHARACTER = /(?!\s)\p{Cc}/u;

/** Longueur au sens du contrat : en points de code (un emoji compte pour un). */
export function termLength(term: string): number {
  return [...term].length;
}

/** Terme envoyé à l'API : sans caractère de contrôle, espaces de bord retirés, longueur bornée. */
export function normalizeTerm(value: string): string {
  const cleaned = value.replace(new RegExp(CONTROL_CHARACTER, 'gu'), '').trim();
  return [...cleaned].slice(0, SEARCH_MAX_LENGTH).join('');
}

/** Plafond par liste (éléments, changements) : 20 par défaut, 50 au plus (contrat). */
export const SEARCH_DEFAULT_LIMIT = 20;
export const SEARCH_MAX_LIMIT = 50;

/** Recherche plein texte : réseau seulement (pas de recherche locale au MVP). */
@Injectable({ providedIn: 'root' })
export class SearchService {
  private readonly api = inject(ApiClient);

  search(query: string, limit = SEARCH_DEFAULT_LIMIT): Observable<SearchResult> {
    return defer(() => {
      const q = query.trim();
      const length = termLength(q);
      if (length < SEARCH_MIN_LENGTH || length > SEARCH_MAX_LENGTH || CONTROL_CHARACTER.test(q)) {
        return throwError(
          () =>
            new ApiError({
              status: 400,
              code: 'invalid-query',
              message: `La recherche compte de ${SEARCH_MIN_LENGTH} à ${SEARCH_MAX_LENGTH} caractères.`,
            }),
        );
      }
      return this.api.get<SearchResult>(ApiRoutes.search, { q, limit });
    });
  }
}
