const LEADING_ARTICLE = /^the\s+/i;
const WORD = /[\p{L}\p{N}]+/gu;

/**
 * Deux initiales du nom anglais d'un élément, pour son emplacement vide : article « The » retiré,
 * première lettre des deux premiers mots, ou deux premières lettres d'un mot seul.
 * « The Trapper » → TR, « Bear Trap » → BT, « Hex: No One Escapes Death » → HN.
 */
export function initialsOf(name: string): string {
  const [first, second] = (name.trim().replace(LEADING_ARTICLE, '').match(WORD) ?? []).map(
    (word) => [...word],
  );
  if (first === undefined) {
    return '';
  }
  const initials = second === undefined ? first.slice(0, 2) : [first[0], second[0]];
  return initials.join('').toLocaleUpperCase('en');
}
