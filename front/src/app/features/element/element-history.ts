import type {
  ChangeBlock,
  ElementDetail,
  HistoryEntry,
  PatchRef,
  Recap,
} from '../../core/api/contract';
import { isCivilDate } from '../../core/format/format';

/** Intervalle de référence de la fiche : dates civiles, bornes incluses, fin ouverte si null. */
export interface HistoryInterval {
  readonly from: string;
  readonly to: string | null;
  /** L'intervalle est celui de la dernière partie mémorisée (et non une période choisie). */
  readonly sinceLastGame: boolean;
}

export interface HistoryRow {
  readonly entry: HistoryEntry;
  /** Patch publié dans l'intervalle : étiquette « Nouveau ». */
  readonly isNew: boolean;
}

export interface HistoryView {
  /** Entrées affichées, du plus récent au plus ancien. */
  readonly rows: readonly HistoryRow[];
  /** Position du repère « Votre dernière partie » (avant `rows[index]`, `rows.length` = en fin) ; null sans intervalle. */
  readonly markerIndex: number | null;
  /** Entrées PTB masquées par le réglage. */
  readonly hiddenPtb: number;
}

export interface Mention {
  readonly patch: PatchRef;
  readonly block: ChangeBlock;
}

/**
 * Intervalle de la fiche : celui transmis par l'écran d'origine (`debut`, `fin`), sinon la date de
 * dernière partie. Une date mal formée dans l'URL est ignorée.
 */
export function resolveInterval(
  routeFrom: string | undefined,
  routeTo: string | undefined,
  lastPlayed: string | null,
): HistoryInterval | null {
  if (isCivilDate(routeFrom)) {
    const to = isCivilDate(routeTo) && routeTo >= routeFrom ? routeTo : null;
    return { from: routeFrom, to, sinceLastGame: routeFrom === lastPlayed && to === null };
  }
  return lastPlayed === null ? null : { from: lastPlayed, to: null, sinceLastGame: true };
}

/** Bornes à transmettre aux liens et à l'API (`fin` omise = dernière version live). */
export function intervalBounds(interval: HistoryInterval): { from: string; to?: string } {
  return interval.to === null ? { from: interval.from } : { from: interval.from, to: interval.to };
}

export function isWithin(date: string, interval: HistoryInterval): boolean {
  return date >= interval.from && (interval.to === null || date <= interval.to);
}

function isVisible(entry: HistoryEntry, showPtb: boolean): boolean {
  return showPtb || entry.patch.channel !== 'ptb';
}

/**
 * Historique affiché : entrées rattachées structurellement (une entrée faite seulement de mentions
 * va dans le repli des correctifs), PTB masquées sauf demande, repère placé entre la dernière entrée
 * de l'intervalle et la première antérieure.
 */
export function historyView(
  history: readonly HistoryEntry[],
  showPtb: boolean,
  interval: HistoryInterval | null,
): HistoryView {
  const structural = history.filter((entry) => entry.blocks.length > 0);
  const visible = structural.filter((entry) => isVisible(entry, showPtb));
  const rows = visible.map((entry) => ({
    entry,
    isNew: interval !== null && isWithin(entry.patch.date, interval),
  }));
  let markerIndex: number | null = null;
  if (interval !== null && rows.length > 0) {
    const firstOlder = rows.findIndex((row) => row.entry.patch.date < interval.from);
    markerIndex = firstOlder === -1 ? rows.length : firstOlder;
  }
  return { rows, markerIndex, hiddenPtb: structural.length - visible.length };
}

/**
 * Nombre de patchs live de l'intervalle qui ont changé l'élément (blocs de rôle `change`) :
 * « N modifications sur la période ». Un patch compte une fois, quel que soit son nombre de blocs ;
 * le « N changements » du récap compte les blocs (règle F13).
 */
export function changesWithin(history: readonly HistoryEntry[], interval: HistoryInterval): number {
  return history.filter(
    (entry) =>
      entry.patch.channel === 'live' &&
      isWithin(entry.patch.date, interval) &&
      entry.blocks.some((block) => block.role === 'change'),
  ).length;
}

/** Ce que le récap ouvre pour un élément : ses changements et correctifs (facette de la période). */
export interface RecapActivity {
  readonly changes: number;
  readonly bugfixes: number;
}

/**
 * Activité de l'élément dans un récap, lue sur ses facettes (règle « Facettes » de api.md), donc
 * exactement ce que le récap filtré sur lui affichera. Null sans facette ou sans rien à montrer.
 */
export function recapActivity(recap: Pick<Recap, 'facets'>, key: string): RecapActivity | null {
  const facet = recap.facets.find((candidate) => candidate.element.key === key);
  return facet === undefined || facet.changes + facet.bugfixes === 0
    ? null
    : { changes: facet.changes, bugfixes: facet.bugfixes };
}

/** Correctifs qui citent l'élément, du plus récent au plus ancien, PTB selon le réglage. */
export function mentionsOf(history: readonly HistoryEntry[], showPtb: boolean): Mention[] {
  return history
    .filter((entry) => isVisible(entry, showPtb))
    .flatMap((entry) => entry.mentions.map((block) => ({ patch: entry.patch, block })));
}

/**
 * Date de sortie affichée : référentiel, sinon première apparition live dans les notes couvertes.
 * `firstSeen` peut être une PTB (élément pas encore sorti) : ce n'est pas une disponibilité.
 */
export function availableSince(
  detail: Pick<ElementDetail, 'releaseDate' | 'firstSeen'>,
): string | null {
  if (isCivilDate(detail.releaseDate)) {
    return detail.releaseDate;
  }
  return detail.firstSeen?.channel === 'live' ? detail.firstSeen.date : null;
}

/** Résumé officiel dans la langue de l'interface, sinon dans l'autre ; `lang` suit le texte rendu. */
export function officialSummary(
  summary: ElementDetail['officialSummary'],
  language: 'fr' | 'en',
): { text: string; lang: 'fr' | 'en' } | null {
  const preferred = language === 'fr' ? summary.fr : summary.en;
  if (preferred !== null && preferred.trim() !== '') {
    return { text: preferred, lang: language };
  }
  const other = language === 'fr' ? summary.en : summary.fr;
  return other !== null && other.trim() !== ''
    ? { text: other, lang: language === 'fr' ? 'en' : 'fr' }
    : null;
}
