import type { ApiProblemCode } from './contract';

/** Codes produits par le client quand aucun ProblemDetails exploitable n'est parvenu. */
export type ClientErrorCode = 'network-unavailable' | 'unexpected';
export type ApiErrorCode = ApiProblemCode | ClientErrorCode;

/** ProblemDetails RFC 9457 tel que l'API le sérialise, extensions comprises. */
export interface ProblemDetails {
  readonly type?: string;
  readonly title?: string;
  readonly status?: number;
  readonly detail?: string;
  readonly code?: string;
  readonly traceId?: string;
}

export interface ApiErrorInit {
  readonly status: number;
  readonly code: string;
  readonly message: string;
  readonly traceId?: string;
}

/**
 * Seule erreur que le reste de l'app connaît. Les appelants branchent sur `code` (stable, contrat),
 * jamais sur le message.
 */
export class ApiError extends Error {
  readonly status: number;
  readonly code: string;
  readonly traceId?: string;

  constructor(init: ApiErrorInit) {
    super(init.message);
    this.name = 'ApiError';
    this.status = init.status;
    this.code = init.code;
    this.traceId = init.traceId;
  }

  is(code: ApiErrorCode): boolean {
    return this.code === code;
  }

  /** La requête n'a jamais atteint l'API : appareil hors ligne, DNS, délai dépassé. */
  get isNetworkFailure(): boolean {
    return this.code === 'network-unavailable';
  }

  /** Erreur côté serveur (5xx) : le réseau passe, l'API ne sait pas répondre. */
  get isServerFailure(): boolean {
    return this.status >= 500;
  }
}
