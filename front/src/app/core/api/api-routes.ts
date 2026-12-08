import type { ElementKind } from './contract';

/** Chemins de l'API (docs/api.md), centralisés : aucun service ne compose d'URL à la main. */
export const ApiRoutes = {
  meta: '/api/meta',
  patches: '/api/patches',
  patch: (id: string) => `/api/patches/${encodeURIComponent(id)}`,
  patchBugfixes: (id: string) => `/api/patches/${encodeURIComponent(id)}/bugfixes`,
  recap: '/api/recap',
  elements: '/api/elements',
  element: (kind: ElementKind, slug: string) =>
    `/api/elements/${encodeURIComponent(kind)}/${encodeURIComponent(slug)}`,
  elementNet: (kind: ElementKind, slug: string) =>
    `/api/elements/${encodeURIComponent(kind)}/${encodeURIComponent(slug)}/net`,
  search: '/api/search',
} as const;
