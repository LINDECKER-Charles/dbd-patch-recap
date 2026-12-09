/** Morceau d'un texte, surligné ou non : rendu en `<mark>` par interpolation, jamais en HTML. */
export interface TextSegment {
  readonly text: string;
  readonly mark: boolean;
}

/**
 * Découpe `text` selon des plages `[début, longueur]` (contrat `/api/search`). Les plages hors du
 * texte sont rognées, vides ignorées, chevauchantes ou contiguës fusionnées.
 */
export function splitHighlights(
  text: string,
  ranges: readonly (readonly [number, number])[],
): TextSegment[] {
  const spans = ranges
    .map(([start, length]) => {
      const from = clamp(Math.trunc(start), 0, text.length);
      return [from, clamp(from + Math.trunc(length), from, text.length)] as const;
    })
    .filter(([from, to]) => to > from)
    .sort((a, b) => a[0] - b[0]);

  const merged: [number, number][] = [];
  for (const [from, to] of spans) {
    const last = merged.at(-1);
    if (last !== undefined && from <= last[1]) {
      last[1] = Math.max(last[1], to);
    } else {
      merged.push([from, to]);
    }
  }

  const segments: TextSegment[] = [];
  let cursor = 0;
  for (const [from, to] of merged) {
    if (from > cursor) segments.push({ text: text.slice(cursor, from), mark: false });
    segments.push({ text: text.slice(from, to), mark: true });
    cursor = to;
  }
  if (cursor < text.length || segments.length === 0) {
    segments.push({ text: text.slice(cursor), mark: false });
  }
  return segments;
}

/**
 * Surlignage côté client d'un nom : toutes les occurrences de la saisie, casse et accents ignorés.
 * Une correspondance floue du serveur (faute de frappe) ne surligne rien.
 */
export function highlightQuery(text: string, query: string): TextSegment[] {
  const needle = fold(query.trim()).folded;
  if (needle === '') {
    return splitHighlights(text, []);
  }
  const { folded, starts, ends } = fold(text);
  const ranges: [number, number][] = [];
  let index = folded.indexOf(needle);
  while (index !== -1) {
    const from = starts[index];
    ranges.push([from, ends[index + needle.length - 1] - from]);
    index = folded.indexOf(needle, index + needle.length);
  }
  return splitHighlights(text, ranges);
}

/** Forme comparable d'un texte, avec la position d'origine de chaque caractère replié. */
function fold(text: string): { folded: string; starts: number[]; ends: number[] } {
  let folded = '';
  const starts: number[] = [];
  const ends: number[] = [];
  for (let index = 0; index < text.length;) {
    const char = String.fromCodePoint(text.codePointAt(index) ?? 0);
    const base = char.normalize('NFD').replace(/\p{M}/gu, '').toLocaleLowerCase('en');
    // Une entrée par unité UTF-16 du texte replié, pour retrouver la plage d'origine.
    starts.push(...Array<number>(base.length).fill(index));
    ends.push(...Array<number>(base.length).fill(index + char.length));
    folded += base;
    index += char.length;
  }
  return { folded, starts, ends };
}

function clamp(value: number, min: number, max: number): number {
  return Math.min(Math.max(value, min), max);
}
