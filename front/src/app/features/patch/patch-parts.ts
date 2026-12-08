import type {
  BlockRole,
  Category,
  ChangeBlock,
  ElementRef,
  PatchDetail,
  PatchRef,
  PatchSection,
  PatchType,
  SourceNoteRef,
  SourceRef,
} from '../../core/api/contract';

/** Rôles repliés par défaut dans le détail (ADR 0005) : seul `change` est ouvert. */
export type FoldedRole = Exclude<BlockRole, 'change'>;

/** Patchs dont les correctifs sont le contenu principal : leurs correctifs s'ouvrent d'office. */
const FIX_PATCH_TYPES: ReadonlySet<PatchType> = new Set<PatchType>(['hotfix', 'bugfix', 'backend']);

interface PartBase {
  readonly key: string;
  /** Sections consécutives de la note, dans leur ordre d'origine. */
  readonly sections: readonly PatchSection[];
  readonly blockCount: number;
}

/** Changements d'une même catégorie, affichés ouverts sous un en-tête de catégorie. */
export interface OpenPart extends PartBase {
  readonly kind: 'open';
  readonly category: Category;
}

/** Correctifs, deltas PTB, problèmes connus, informations : repli à déplier. */
export interface FoldedPart extends PartBase {
  readonly kind: 'folded';
  readonly role: FoldedRole;
  readonly openByDefault: boolean;
}

export type PatchPart = OpenPart | FoldedPart;

/**
 * Découpe la note en parties sans en changer l'ordre : les sections consécutives de même
 * catégorie (changements) ou de même rôle (repliés) se regroupent ; les sections vides sont omises.
 * Une section qui ne porte que des notes suit la partie de la section qu'elle introduit.
 * Seuls les correctifs peuvent s'ouvrir d'office : pour un hotfix, un bugfix, un backend, ou une
 * note sans changement. Deltas PTB, problèmes connus et informations restent repliés.
 */
export function buildPatchParts(detail: PatchDetail): PatchPart[] {
  const sections = detail.sections.filter((section) => section.blocks.length > 0);
  const hasChanges = sections.some((section) => section.role === 'change');
  const fixesFirst = FIX_PATCH_TYPES.has(detail.patch.type);
  const parts: PatchPart[] = [];

  let carried: PatchSection[] = [];

  sections.forEach((section, index) => {
    if (introducesNext(section, sections[index + 1])) {
      carried.push(section);
      return;
    }
    const incoming = [...carried, section];
    carried = [];
    const last = parts.at(-1);
    if (last !== undefined && continues(last, section)) {
      parts[parts.length - 1] = {
        ...last,
        sections: [...last.sections, ...incoming],
        blockCount: last.blockCount + countedBlocks(incoming),
      };
      return;
    }
    const base = {
      key: `part-${parts.length}`,
      sections: incoming,
      blockCount: countedBlocks(incoming),
    };
    parts.push(
      section.role === 'change'
        ? { ...base, kind: 'open', category: section.category }
        : {
            ...base,
            kind: 'folded',
            role: section.role,
            openByDefault: section.role === 'bugfix' && (!hasChanges || fixesFirst),
          },
    );
  });
  return parts;
}

/**
 * Un bloc `meta` logé dans une section de changements est une note de section (introduction,
 * avertissement), pas un changement : il est rendu sans carte et sort des comptes (api.md).
 */
export function isSectionNote(block: ChangeBlock, section: PatchSection): boolean {
  return section.role === 'change' && block.role === 'meta';
}

function countedBlocks(sections: readonly PatchSection[]): number {
  return sections.reduce(
    (total, section) =>
      total + section.blocks.filter((block) => !isSectionNote(block, section)).length,
    0,
  );
}

/**
 * Section de changements qui ne porte que des notes et que la section suivante prolonge dans le
 * même chemin (« Content Updates » avant « Content Updates › Survivor Perk Updates ») : elle
 * s'affiche en tête de celle-ci plutôt que sous un titre de catégorie sans changement.
 */
function introducesNext(section: PatchSection, next: PatchSection | undefined): boolean {
  return (
    next !== undefined &&
    next.role === 'change' &&
    countedBlocks([section]) === 0 &&
    section.role === 'change' &&
    section.path.length < next.path.length &&
    section.path.every((segment, index) => segment === next.path[index])
  );
}

function continues(part: PatchPart, section: PatchSection): boolean {
  return part.kind === 'open'
    ? section.role === 'change' && section.category === part.category
    : section.role === part.role;
}

/** Partie qui contient un bloc (`?changement=<id>`), null si le bloc n'est pas dans la note. */
export function partContaining(parts: readonly PatchPart[], blockId: string): PatchPart | null {
  return (
    parts.find((part) =>
      part.sections.some((section) => section.blocks.some((block) => block.id === blockId)),
    ) ?? null
  );
}

/** Replis ouverts au chargement : ceux ouverts d'office, et celui du changement visé. */
export function initiallyExpanded(
  parts: readonly PatchPart[],
  targetBlockId: string | null,
): ReadonlySet<string> {
  const keys = new Set(
    parts.filter((part) => part.kind === 'folded' && part.openByDefault).map((part) => part.key),
  );
  const target = targetBlockId === null ? null : partContaining(parts, targetBlockId);
  if (target?.kind === 'folded') {
    keys.add(target.key);
  }
  return keys;
}

/** Élément montré par la carte : le plus précis du chemin (le propriétaire est dans `owner`). */
export function blockElement(block: ChangeBlock): ElementRef | null {
  return block.elementPath.at(-1) ?? null;
}

/** Éléments cités par un bloc (correctifs surtout), hors l'élément déjà en tête de carte. */
export function citedElements(block: ChangeBlock): ElementRef[] {
  const shown = blockElement(block)?.key;
  const seen = new Set<string>();
  return block.mentions.filter((element) => {
    if (element.key === shown || seen.has(element.key)) {
      return false;
    }
    seen.add(element.key);
    return true;
  });
}

/** Une note du patch, présentée par le bloc de référence de la charte (citation = son titre). */
export function noteAsSource(note: SourceNoteRef, patch: PatchRef): SourceRef {
  return {
    patchId: patch.id,
    version: patch.version,
    noteId: note.id,
    sectionPath: [],
    url: note.url,
    source: note.source,
    publishedAt: note.publishedAt,
    archivedAt: note.archivedAt,
    online: note.online,
  };
}
