import type { Language } from '../preferences/preferences';

/** Espace insécable : dates, nombres, avant « : », autour de « · ». */
export const NBSP = ' ';
/** Séparateur « · » insécable des lignes de méta. */
export const DOT = `${NBSP}·${NBSP}`;

// Tables figées : le rendu ne dépend ni d'ICU ni de la version du moteur.
const MONTHS_SHORT: Readonly<Record<Language, readonly string[]>> = {
  fr: [
    'janv.',
    'févr.',
    'mars',
    'avr.',
    'mai',
    'juin',
    'juil.',
    'août',
    'sept.',
    'oct.',
    'nov.',
    'déc.',
  ],
  en: ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'],
};
const MONTHS_LONG: Readonly<Record<Language, readonly string[]>> = {
  fr: [
    'janvier',
    'février',
    'mars',
    'avril',
    'mai',
    'juin',
    'juillet',
    'août',
    'septembre',
    'octobre',
    'novembre',
    'décembre',
  ],
  en: [
    'January',
    'February',
    'March',
    'April',
    'May',
    'June',
    'July',
    'August',
    'September',
    'October',
    'November',
    'December',
  ],
};

export interface CivilDate {
  readonly year: number;
  readonly month: number;
  readonly day: number;
}

/** `YYYY-MM-DD` découpé à la main : `new Date()` décalerait le jour selon le fuseau. */
export function parseCivilDate(value: string): CivilDate {
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value);
  if (!match) {
    throw new Error(`Date civile invalide : ${value}`);
  }
  const [year, month, day] = [Number(match[1]), Number(match[2]), Number(match[3])];
  const daysInMonth = new Date(Date.UTC(year, month, 0)).getUTCDate();
  if (month < 1 || month > 12 || day < 1 || day > daysInMonth) {
    throw new Error(`Date civile invalide : ${value}`);
  }
  return { year, month, day };
}

export function isCivilDate(value: unknown): value is string {
  if (typeof value !== 'string') {
    return false;
  }
  try {
    parseCivilDate(value);
    return true;
  } catch {
    return false;
  }
}

/** Jour UTC d'un horodatage ISO 8601. */
export function timestampToCivilDate(timestamp: string): string {
  const date = new Date(timestamp);
  if (Number.isNaN(date.getTime())) {
    throw new Error(`Horodatage invalide : ${timestamp}`);
  }
  return date.toISOString().slice(0, 10);
}

/** « 15 sept. 2026 » / « Sep 15, 2026 ». */
export function formatShortDate(value: string, language: Language): string {
  const { year, month, day } = parseCivilDate(value);
  return `${formatDayMonth(day, month, language)}${language === 'fr' ? NBSP : `,${NBSP}`}${year}`;
}

/** « 15 sept. » / « Sep 15 ». */
export function formatShortDateWithoutYear(value: string, language: Language): string {
  const { month, day } = parseCivilDate(value);
  return formatDayMonth(day, month, language);
}

/** Bornes d'une période ; l'année du début est omise quand elle égale celle de la fin. */
export function formatDateRange(
  from: string,
  to: string,
  language: Language,
): { start: string; end: string } {
  const sameYear = parseCivilDate(from).year === parseCivilDate(to).year;
  return {
    start: sameYear ? formatShortDateWithoutYear(from, language) : formatShortDate(from, language),
    end: formatShortDate(to, language),
  };
}

/** « décembre 2026 » / « December 2026 » (capitale initiale par le style en français). */
export function formatMonthYear(value: string, language: Language): string {
  const { year, month } = parseCivilDate(value);
  return `${MONTHS_LONG[language][month - 1]}${NBSP}${year}`;
}

/** Date courte d'un horodatage (« archivée le 18 nov. 2026 »). */
export function formatTimestamp(timestamp: string, language: Language): string {
  return formatShortDate(timestampToCivilDate(timestamp), language);
}

/** « 1 116 » (espace insécable) / « 1,116 ». */
export function formatNumber(value: number, language: Language): string {
  const negative = value < 0;
  const [integer, decimals] = Math.abs(value).toString().split('.');
  const grouped = integer.replace(/\B(?=(\d{3})+(?!\d))/g, language === 'fr' ? NBSP : ',');
  const fraction = decimals === undefined ? '' : `${language === 'fr' ? ',' : '.'}${decimals}`;
  return `${negative ? '-' : ''}${grouped}${fraction}`;
}

/** Français : 0 et 1 au singulier. Anglais : 1 seul. */
export function isSingular(count: number, language: Language): boolean {
  return language === 'fr' ? Math.abs(count) < 2 : count === 1;
}

export function plural(count: number, language: Language, one: string, other: string): string {
  return isSingular(count, language) ? one : other;
}

/** « 3 changements », « 1 patch », « 0 changement ». */
export function formatCount(count: number, language: Language, one: string, other: string): string {
  return `${formatNumber(count, language)}${NBSP}${plural(count, language, one, other)}`;
}

function formatDayMonth(day: number, month: number, language: Language): string {
  const name = MONTHS_SHORT[language][month - 1];
  return language === 'fr' ? `${day}${NBSP}${name}` : `${name}${NBSP}${day}`;
}
