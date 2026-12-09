/**
 * Sélection d'un groupe de puces : vide = « Toutes ». Choisir une puce l'ajoute ou la retire ;
 * retirer la dernière revient à « Toutes ». L'ordre suit celui des options.
 */
export function toggleFilter(
  selected: readonly string[],
  key: string,
  order: readonly string[],
): readonly string[] {
  const next = new Set(selected);
  if (next.has(key)) {
    next.delete(key);
  } else {
    next.add(key);
  }
  return order.filter((option) => next.has(option));
}
