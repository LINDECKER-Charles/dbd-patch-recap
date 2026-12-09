import type { ChangeLine } from '../../../core/api/contract';

export interface DisplayedLine {
  readonly line: ChangeLine;
  /** Première ligne d'une suite de notes de développeur : porte l'étiquette. */
  readonly startsDevNote: boolean;
}

/**
 * Lignes affichées d'un bloc, dans l'ordre de la note et sans réécriture. Seule une ligne-titre qui
 * répète le nom déjà affiché en tête de carte est omise.
 */
export function displayedLines(
  lines: readonly ChangeLine[],
  title: string | null,
): DisplayedLine[] {
  const repeated = title === null ? null : normalize(title);
  const kept = lines.filter(
    (line) => !(line.heading && repeated !== null && normalize(line.text) === repeated),
  );
  return kept.map((line, index) => ({
    line,
    startsDevNote: line.devNote && (index === 0 || !kept[index - 1].devNote),
  }));
}

function normalize(value: string): string {
  return value.trim().replace(/:$/, '').toLocaleLowerCase('en');
}
