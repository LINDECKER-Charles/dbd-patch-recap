import type { SourceRef } from '../../../core/api/contract';

/** Séparateur de niveaux d'un chemin de section. */
export const PATH_SEPARATOR = ' › ';

/**
 * Chemin de section affiché par le lien court : le dernier niveau est omis quand il répète le nom
 * de l'élément déjà écrit dans la carte (« Survivor Perks › Sprint Burst » → « Survivor Perks »).
 */
export function sourcePathLabel(source: SourceRef, elementName?: string | null): string {
  const path = [...source.sectionPath];
  const last = path.at(-1);
  if (
    elementName &&
    last !== undefined &&
    path.length > 1 &&
    normalize(last) === normalize(elementName)
  ) {
    path.pop();
  }
  return path.join(PATH_SEPARATOR);
}

/** La note d'origine est consultable en ligne. */
export function isSourceLive(source: { url: string | null; online: boolean }): boolean {
  return source.online && source.url !== null && source.url.trim() !== '';
}

function normalize(value: string): string {
  return value.trim().replace(/:$/, '').toLocaleLowerCase('en');
}
