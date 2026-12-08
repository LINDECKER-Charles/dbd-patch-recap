import type { PatchSummary, PatchType } from '../../core/api/contract';
import { PATCH_TYPE_MODIFIER } from '../../core/labels/labels';

/** Types filtrables : la PTB a sa propre bascule (« Afficher les PTB »). */
export type LivePatchType = Exclude<PatchType, 'ptb'>;

export const LIVE_PATCH_TYPES: readonly LivePatchType[] = [
  'chapter',
  'mid-chapter',
  'hotfix',
  'bugfix',
  'backend',
];

export interface TimelineFilters {
  /** Vide : tous les types. */
  readonly types: readonly LivePatchType[];
  readonly showPtb: boolean;
}

/** Une entrée du journal, dans l'ordre d'affichage. */
export type JournalEntry =
  | { readonly kind: 'month'; readonly key: string; readonly date: string }
  | { readonly kind: 'patches'; readonly key: string; readonly patches: readonly PatchSummary[] }
  | { readonly kind: 'last-game'; readonly key: string; readonly date: string }
  | { readonly kind: 'incomplete'; readonly key: string };

export function isPtb(patch: Pick<PatchSummary, 'channel' | 'type'>): boolean {
  return patch.channel === 'ptb' || patch.type === 'ptb';
}

/** Plus récent d'abord ; à date égale, l'ordre de l'API est conservé (tri stable). */
export function sortNewestFirst(patches: readonly PatchSummary[]): PatchSummary[] {
  return [...patches].sort((a, b) => (a.date < b.date ? 1 : a.date > b.date ? -1 : 0));
}

/**
 * Le filtre de type porte sur les patchs live ; les PTB ne dépendent que de leur bascule, pour que
 * « dont N PTB » corresponde toujours aux lignes affichées.
 */
export function filterTimeline(
  patches: readonly PatchSummary[],
  filters: TimelineFilters,
): PatchSummary[] {
  const types = new Set<PatchType>(filters.types);
  return patches.filter((patch) =>
    isPtb(patch) ? filters.showPtb : types.size === 0 || types.has(patch.type),
  );
}

/**
 * Journal groupé par mois (patchs du plus récent au plus ancien). Deux repères coupent la liste :
 * - « Votre dernière partie », avant le premier patch publié avant cette date. Un patch du jour même
 *   reste au-dessus : le récap compte sa date de début (incluse) ;
 * - « Notes incomplètes », avant chaque suite de patchs dont la note n'est qu'un résumé.
 * Un repère au milieu d'un mois ferme la liste et en rouvre une, sans nouveau titre de mois.
 */
export function buildJournal(
  patches: readonly PatchSummary[],
  lastPlayed: string | null,
): JournalEntry[] {
  const entries: JournalEntry[] = [];
  const lastGameIndex =
    lastPlayed === null ? -1 : patches.findIndex((patch) => patch.date < lastPlayed);
  let run: PatchSummary[] = [];
  let month: string | null = null;

  const flush = () => {
    if (run.length > 0) {
      entries.push({ kind: 'patches', key: `run-${run[0].id}`, patches: run });
      run = [];
    }
  };

  patches.forEach((patch, index) => {
    if (index === lastGameIndex && lastPlayed !== null) {
      flush();
      entries.push({ kind: 'last-game', key: 'last-game', date: lastPlayed });
    }
    if (!patch.complete && (index === 0 || patches[index - 1].complete)) {
      flush();
      entries.push({ kind: 'incomplete', key: `incomplete-${patch.id}` });
    }
    const patchMonth = patch.date.slice(0, 7);
    if (patchMonth !== month) {
      flush();
      month = patchMonth;
      entries.push({ kind: 'month', key: `month-${patchMonth}`, date: patch.date });
    }
    run.push(patch);
  });
  flush();
  return entries;
}

// ---------- Paramètres d'URL (`types=chapitre,hotfix`, `ptb=1`) ----------

/** Valeurs inconnues ignorées ; ordre des options, sans doublon. */
export function parseTypeFilter(raw: string | null | undefined): LivePatchType[] {
  const slugs = new Set((raw ?? '').split(',').map((slug) => slug.trim()));
  return LIVE_PATCH_TYPES.filter((type) => slugs.has(PATCH_TYPE_MODIFIER[type]));
}

export function serializeTypeFilter(types: readonly LivePatchType[]): string | null {
  return types.length === 0
    ? null
    : LIVE_PATCH_TYPES.filter((type) => types.includes(type))
        .map((type) => PATCH_TYPE_MODIFIER[type])
        .join(',');
}

export function isLivePatchType(value: string): value is LivePatchType {
  return (LIVE_PATCH_TYPES as readonly string[]).includes(value);
}

/** `1` / `0` ; toute autre valeur : préférence de l'appareil. */
export function parsePtbFlag(raw: string | null | undefined): boolean | null {
  return raw === '1' ? true : raw === '0' ? false : null;
}
