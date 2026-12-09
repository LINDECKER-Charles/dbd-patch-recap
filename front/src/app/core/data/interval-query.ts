import type { QueryParams } from '../api/api-client';

/** Bornes d'intervalle du contrat : `from` ou `fromVersion` (exactement un), `to` ou `toVersion`. */
export interface IntervalQuery {
  readonly from?: string;
  readonly fromVersion?: string;
  readonly to?: string;
  readonly toVersion?: string;
}

/** Intervalle du récap et de l'état net : `includePtb` ajoute les étapes PTB de l'intervalle. */
export interface RecapQuery extends IntervalQuery {
  readonly includePtb?: boolean;
}

/** Paramètres HTTP ; une requête mal formée est une erreur de programmation, pas d'utilisateur. */
export function intervalParams(query: IntervalQuery): QueryParams {
  if ((query.from === undefined) === (query.fromVersion === undefined)) {
    throw new Error('Intervalle : exactement un de from / fromVersion est requis.');
  }
  if (query.to !== undefined && query.toVersion !== undefined) {
    throw new Error('Intervalle : to et toVersion sont exclusifs.');
  }
  return {
    from: query.from,
    fromVersion: query.fromVersion,
    to: query.to,
    toVersion: query.toVersion,
  };
}

/** Paramètres HTTP d'un intervalle avec PTB (récap, état net). */
export function recapParams(query: RecapQuery): QueryParams {
  return { ...intervalParams(query), includePtb: query.includePtb ?? false };
}

/** Clé de cache stable d'un intervalle. */
export function intervalId(query: IntervalQuery): string {
  const start = query.from ?? `v${query.fromVersion}`;
  const end = query.to ?? (query.toVersion === undefined ? 'latest' : `v${query.toVersion}`);
  return `${start}..${end}`;
}

const PTB_SUFFIX = ':ptb';

/** Clé de cache d'un intervalle avec PTB : avec ou sans PTB, ce ne sont pas les mêmes données. */
export function recapQueryId(query: RecapQuery): string {
  return `${intervalId(query)}${query.includePtb ? PTB_SUFFIX : ''}`;
}

/** La donnée enregistrée sous cette clé comprend les PTB. */
export function includesPtb(queryId: string): boolean {
  return queryId.endsWith(PTB_SUFFIX);
}
