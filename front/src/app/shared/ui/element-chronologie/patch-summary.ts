import type { CategoryCount, ElementKind, PatchSummary } from '../../../core/api/contract';

/** Catégories citées au plus dans le résumé d'une ligne de chronologie. */
export const SUMMARY_CATEGORY_LIMIT = 3;

/** Familles annoncées comme faits marquants d'un chapitre, dans cet ordre. */
export const HIGHLIGHT_KINDS: readonly ElementKind[] = ['killer', 'survivor', 'map', 'perk'];

/** Catégories les plus touchées, par nombre décroissant (ordre de l'API à égalité). */
export function topCategories(categories: readonly CategoryCount[]): {
  keys: CategoryCount['key'][];
  truncated: boolean;
} {
  const sorted = [...categories]
    .filter((category) => category.count > 0)
    .sort((a, b) => b.count - a.count);
  return {
    keys: sorted.slice(0, SUMMARY_CATEGORY_LIMIT).map((category) => category.key),
    truncated: sorted.length > SUMMARY_CATEGORY_LIMIT,
  };
}

/**
 * Comptes d'un patch (« 48 changements », « 12 correctifs »), partagés par la chronologie et la
 * fiche patch : les correctifs s'ajoutent s'il y en a ; un patch fait de seuls correctifs ne se
 * dit pas « 0 changement ».
 */
export function patchCounts(
  patch: Pick<PatchSummary, 'changeCount' | 'bugfixCount'>,
  number: (value: number) => string,
  nouns: { changeNoun(n: number): string; fixNoun(n: number): string },
): string[] {
  const parts: string[] = [];
  if (patch.changeCount > 0 || patch.bugfixCount === 0) {
    parts.push(`${number(patch.changeCount)} ${nouns.changeNoun(patch.changeCount)}`);
  }
  if (patch.bugfixCount > 0) {
    parts.push(`${number(patch.bugfixCount)} ${nouns.fixNoun(patch.bugfixCount)}`);
  }
  return parts;
}

/** Faits marquants d'un patch : nouveaux éléments des familles suivies. */
export function highlights(patch: PatchSummary): { kind: ElementKind; count: number }[] {
  return HIGHLIGHT_KINDS.flatMap((kind) => {
    const count = patch.newContent.find((entry) => entry.kind === kind)?.count ?? 0;
    return count > 0 ? [{ kind, count }] : [];
  });
}
