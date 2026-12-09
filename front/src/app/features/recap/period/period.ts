import { isCivilDate, parseCivilDate } from '../../../core/format/format';

export type PeriodMode = 'date' | 'version';

/** Saisie de la feuille « Changer la période ». Chaîne vide : champ non rempli. */
export interface PeriodDraft {
  readonly mode: PeriodMode;
  readonly fromDate: string;
  readonly fromVersion: string;
  readonly toDate: string;
}

/** Période validée, prête pour l'URL du récap. `to` absent : jusqu'à aujourd'hui. */
export interface PeriodSelection {
  readonly from?: string;
  readonly fromVersion?: string;
  readonly to?: string;
  /** Retenir le début comme date de dernière partie (F8). */
  readonly remember: boolean;
}

export type PeriodError = 'required' | 'future' | 'after-end' | 'before-first';

export interface PeriodErrors {
  readonly from: PeriodError | null;
  readonly to: PeriodError | null;
}

export type PeriodShortcut = '1m' | '3m' | '6m' | '1y' | 'all';
export const PERIOD_SHORTCUTS: readonly PeriodShortcut[] = ['1m', '3m', '6m', '1y', 'all'];

const SHORTCUT_MONTHS: Readonly<Record<Exclude<PeriodShortcut, 'all'>, number>> = {
  '1m': 1,
  '3m': 3,
  '6m': 6,
  '1y': 12,
};

/**
 * Contrôles de la saisie. `firstDate` : date de la plus ancienne version connue (null si la
 * liste n'est pas chargée). Les dates civiles `YYYY-MM-DD` se comparent comme des chaînes.
 */
export function validatePeriod(
  draft: PeriodDraft,
  today: string,
  firstDate: string | null,
): PeriodErrors {
  const to = draft.toDate === '' ? null : draft.toDate;
  const toError = to === null ? null : !isCivilDate(to) ? 'required' : to > today ? 'future' : null;

  let fromError: PeriodError | null;
  if (draft.mode === 'version') {
    fromError = draft.fromVersion === '' ? 'required' : null;
  } else if (!isCivilDate(draft.fromDate)) {
    fromError = 'required';
  } else if (draft.fromDate > today) {
    fromError = 'future';
  } else if (to !== null && toError === null && draft.fromDate > to) {
    fromError = 'after-end';
  } else if (firstDate !== null && draft.fromDate < firstDate && (to ?? today) < firstDate) {
    fromError = 'before-first';
  } else {
    fromError = null;
  }
  return { from: fromError, to: toError };
}

export function isValidPeriod(errors: PeriodErrors): boolean {
  return errors.from === null && errors.to === null;
}

export function toSelection(draft: PeriodDraft, remember: boolean): PeriodSelection {
  const to = draft.toDate === '' ? undefined : draft.toDate;
  return draft.mode === 'version'
    ? { fromVersion: draft.fromVersion, to, remember: false }
    : { from: draft.fromDate, to, remember };
}

/** Début d'un raccourci ; null si « Depuis le début » sans plancher connu. */
export function shortcutStart(
  shortcut: PeriodShortcut,
  today: string,
  floorDate: string | null,
): string | null {
  return shortcut === 'all' ? floorDate : subtractMonths(today, SHORTCUT_MONTHS[shortcut]);
}

/** Recule de `months` mois ; le jour est ramené au dernier jour du mois s'il n'existe pas. */
export function subtractMonths(date: string, months: number): string {
  const { year, month, day } = parseCivilDate(date);
  const index = year * 12 + (month - 1) - months;
  const targetYear = Math.floor(index / 12);
  const targetMonth = (index % 12) + 1;
  const lastDay = new Date(Date.UTC(targetYear, targetMonth, 0)).getUTCDate();
  return `${pad(targetYear, 4)}-${pad(targetMonth, 2)}-${pad(Math.min(day, lastDay), 2)}`;
}

function pad(value: number, length: number): string {
  return value.toString().padStart(length, '0');
}
