import {
  type BugfixSummary,
  type ElementKind,
  type ElementRef,
  FACET_KINDS,
  type Recap,
  type RecapFacet,
  type RecapItem,
} from '../../core/api/contract';
import { PLACEHOLDER_SHAPE } from '../../core/labels/labels';
import type { RoleFilter } from '../../core/preferences/preferences';
import type { FacetRow, SelectedElement } from '../../shared/ui/galerie-filtres/galerie-filtres';
import {
  elementKeys,
  filterRecap,
  type KeyRoles,
  keyRoles,
  NO_FILTERS,
  roleMatches,
} from './recap-view';

export type { FacetRow, SelectedElement };

/**
 * Galerie de filtres du récap (portraits et icônes) : rangées et sélection dérivées de
 * `Recap.facets` (règle « Facettes » de docs/api.md). Fonctions pures, sans Angular.
 */

/**
 * Rangées de la galerie dans l'ordre de `FACET_KINDS`, restreintes au rôle actif (les éléments
 * neutres restent) ; une rangée vide n'existe pas. Sous un rôle, les comptes sont ceux de la vue
 * (`roleFacets`).
 */
export function facetRows(
  recap: Recap,
  role: RoleFilter,
  roles: KeyRoles = keyRoles(recap),
): FacetRow[] {
  const byKind = new Map<ElementKind, RecapFacet[]>();
  for (const facet of role === 'both' ? recap.facets : roleFacets(recap, role, roles)) {
    const facets = byKind.get(facet.element.kind) ?? [];
    facets.push(facet);
    byKind.set(facet.element.kind, facets);
  }
  return FACET_KINDS.filter((kind) => byKind.has(kind)).map((kind) => ({
    kind,
    facets: byKind.get(kind) ?? [],
  }));
}

/**
 * Facettes du rôle `role` (neutres comprises), chacune avec les comptes que `filterRecap` garde sur
 * sa seule clé sous ce rôle : `RecapFacet` compte tous rôles confondus, alors que le rôle écarte
 * des items et des correctifs (une map neutre perd sous Survivants les correctifs liés à un
 * tueur). Une facette que le rôle vide n'est pas proposée. Chaque clé n'est jugée que sur les
 * items et correctifs qui la citent (`scopeByKey`) : même règle, sans repasser tout le récap par
 * facette.
 */
function roleFacets(recap: Recap, role: RoleFilter, roles: KeyRoles): RecapFacet[] {
  const scoped = scopeByKey(recap);
  return recap.facets.flatMap((facet) => {
    const key = facet.element.key;
    if (!roleMatches(role, facet.element.role)) {
      return [];
    }
    const kept = filterRecap(scoped(key), { ...NO_FILTERS, role, elements: [key] }, roles);
    return kept.changeCount + kept.bugfixCount === 0
      ? []
      : [{ ...facet, changes: kept.changeCount, bugfixes: kept.bugfixCount }];
  });
}

/**
 * Récap réduit, pour une clé, aux items et blocs de correctif qui la citent. Sur-ensemble de ce que
 * le filtre d'élément retient (élément, mentions et leurs propriétaires ; clés de chaque correctif) :
 * `filterRecap` sur ce récap réduit et sur le récap entier donnent les mêmes comptes pour cette clé.
 */
function scopeByKey(recap: Recap): (key: string) => Recap {
  const items = new Map<string, RecapItem[]>();
  for (const item of recap.items) {
    const mentions = item.steps.flatMap((step) => step.blocks.flatMap((block) => block.mentions));
    for (const key of elementKeys(item.element === null ? mentions : [item.element, ...mentions])) {
      append(items, key, item);
    }
  }
  const blocks = new Map<string, Map<BugfixSummary, number[]>>();
  for (const summary of recap.bugfixes) {
    summary.keys.forEach((keys, index) => {
      for (const key of keys) {
        const bySummary = blocks.get(key) ?? new Map<BugfixSummary, number[]>();
        append(bySummary, summary, index);
        blocks.set(key, bySummary);
      }
    });
  }
  return (key) => ({
    ...recap,
    items: items.get(key) ?? [],
    bugfixes: [...(blocks.get(key) ?? [])].map(([summary, indexes]) => ({
      ...summary,
      count: indexes.length,
      keys: indexes.map((index) => summary.keys[index]),
      categories: indexes.map((index) => summary.categories[index]),
    })),
  });
}

function append<K, V>(map: Map<K, V[]>, key: K, value: V): void {
  const values = map.get(key);
  if (values === undefined) {
    map.set(key, [value]);
  } else {
    values.push(value);
  }
}

/** Type et slug d'une clé filtrable (`kind:slug`) ; null pour un autre type. */
export function parseFacetKey(key: string): { kind: ElementKind; slug: string } | null {
  const separator = key.indexOf(':');
  const kind = key.slice(0, separator) as ElementKind;
  const slug = key.slice(separator + 1);
  return separator > 0 && slug.length > 0 && FACET_KINDS.includes(kind) ? { kind, slug } : null;
}

/** Type d'une clé (`kind:slug`), quel qu'il soit ; null si le préfixe n'est pas un type connu. */
export function keyKind(key: string): ElementKind | null {
  const prefix = key.slice(0, Math.max(key.indexOf(':'), 0));
  return Object.hasOwn(PLACEHOLDER_SHAPE, prefix) ? (prefix as ElementKind) : null;
}

/** Nom de repli d'une clé dont l'élément est inconnu : son slug mis en forme, jamais la clé. */
export function keyLabel(key: string): string {
  return key
    .slice(key.indexOf(':') + 1)
    .split('-')
    .filter((word) => word.length > 0)
    .map((word) => word.charAt(0).toUpperCase() + word.slice(1))
    .join(' ');
}

/** Clés choisies absentes des facettes de la période, à résoudre par leur fiche. */
export function unknownKeys(recap: Recap, keys: readonly string[]): string[] {
  const known = new Set(recap.facets.map((facet) => facet.element.key));
  return keys.filter((key) => !known.has(key));
}

/**
 * Sélection dans l'ordre du choix. Une clé inconnue de la période (lien d'une fiche, autre
 * période) reste choisie : elle filtre, et le récap dit qu'aucun changement ne correspond. Son nom
 * vient de sa fiche (`resolved`), à défaut de son slug mis en forme ; sa famille, de son préfixe.
 */
export function selectedElements(
  recap: Recap,
  keys: readonly string[],
  resolved: ReadonlyMap<string, ElementRef> = new Map(),
): SelectedElement[] {
  const byKey = new Map(recap.facets.map((facet) => [facet.element.key, facet.element]));
  return keys.map((key) => {
    const element = byKey.get(key) ?? resolved.get(key) ?? null;
    return {
      key,
      element,
      kind: element?.kind ?? keyKind(key),
      label: element?.name ?? keyLabel(key),
    };
  });
}

/** Ajoute la clé en fin de sélection, ou la retire. */
export function toggleElement(keys: readonly string[], key: string): readonly string[] {
  return keys.includes(key) ? keys.filter((candidate) => candidate !== key) : [...keys, key];
}

/**
 * Passer à un rôle retire les éléments choisis de l'autre rôle. Une clé inconnue de la période
 * est gardée : son rôle n'est pas connu.
 */
export function keepRole(
  keys: readonly string[],
  roles: KeyRoles | null,
  role: RoleFilter,
): readonly string[] {
  return roles === null ? keys : keys.filter((key) => roleMatches(role, roles.get(key) ?? null));
}

/**
 * Rôle de la vue quand l'URL n'en porte pas : la préférence, sauf si un élément choisi est de
 * l'autre rôle (lien partagé par quelqu'un d'un autre réglage) ; la vue passe alors aux deux rôles,
 * sans toucher la préférence. Une clé hors facettes est neutre.
 */
export function viewRole(
  preferred: RoleFilter,
  keys: readonly string[],
  roles: KeyRoles,
): RoleFilter {
  return keys.every((key) => roleMatches(preferred, roles.get(key) ?? null)) ? preferred : 'both';
}
