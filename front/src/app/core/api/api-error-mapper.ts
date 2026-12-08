import { HttpErrorResponse } from '@angular/common/http';
import { TimeoutError } from 'rxjs';
import { ApiError, type ProblemDetails } from './api-error';

/** Traduit n'importe quel échec d'appel en `ApiError`. */
export function toApiError(cause: unknown): ApiError {
  if (cause instanceof ApiError) {
    return cause;
  }
  if (cause instanceof TimeoutError) {
    return new ApiError({
      status: 0,
      code: 'network-unavailable',
      message: "L'API met trop de temps à répondre.",
    });
  }
  if (!(cause instanceof HttpErrorResponse)) {
    return new ApiError({
      status: 0,
      code: 'unexpected',
      message: cause instanceof Error ? cause.message : 'Erreur inattendue.',
    });
  }
  // Statut 0 : la requête n'a jamais abouti. Le distinguer évite d'annoncer une erreur serveur
  // alors que l'appareil est hors ligne.
  if (cause.status === 0) {
    return new ApiError({
      status: 0,
      code: 'network-unavailable',
      message: "L'API est injoignable.",
    });
  }
  const problem = readProblemDetails(cause.error);
  return new ApiError({
    status: cause.status,
    code: problem?.code ?? 'unexpected',
    message: problem?.detail ?? problem?.title ?? cause.message,
    traceId: problem?.traceId,
  });
}

function readProblemDetails(body: unknown): ProblemDetails | null {
  if (typeof body === 'object' && body !== null) {
    return body as ProblemDetails;
  }
  // Un relais (edge, nginx) peut renvoyer le corps en texte : tenter le parse évite de perdre un
  // vrai ProblemDetails.
  if (typeof body === 'string') {
    try {
      const parsed: unknown = JSON.parse(body);
      return typeof parsed === 'object' && parsed !== null ? (parsed as ProblemDetails) : null;
    } catch {
      return null;
    }
  }
  return null;
}
