import type { Category, ElementKind, Nature, PatchType } from '../../../core/api/contract';
import type { RoleFilter } from '../../../core/preferences/preferences';
import type { PictoName } from './picto-paths';

export { PICTO_PATHS, type PictoName } from './picto-paths';

/** Pictogramme d'une famille d'éléments : emplacement sans image, catégorie, rôle. */
export const KIND_PICTO: Readonly<Record<ElementKind, PictoName>> = {
  killer: 'tueur',
  power: 'pouvoir',
  survivor: 'survivant',
  perk: 'competence',
  addon: 'addon',
  item: 'objet',
  offering: 'offrande',
  map: 'map',
  realm: 'royaume',
  chapter: 'chapitre',
  mode: 'mode',
  system: 'systeme',
};

export const NATURE_PICTO: Readonly<Record<Nature, PictoName>> = {
  addition: 'ajout',
  buff: 'buff',
  nerf: 'nerf',
  rework: 'refonte',
  removal: 'retrait',
  fix: 'correctif',
  comfort: 'confort',
  unclassified: 'non-classee',
};

/** Une catégorie d'éléments reprend le pictogramme de sa famille. */
export const CATEGORY_PICTO: Readonly<Record<Category, PictoName>> = {
  'new-content': 'nouveau',
  killers: KIND_PICTO.killer,
  survivors: KIND_PICTO.survivor,
  perks: KIND_PICTO.perk,
  addons: KIND_PICTO.addon,
  items: KIND_PICTO.item,
  offerings: KIND_PICTO.offering,
  maps: KIND_PICTO.map,
  systems: KIND_PICTO.system,
  ui: 'interface',
  events: 'evenement',
  other: 'autre',
};

/** Un patch de bugfix est un correctif : même pictogramme que la nature. */
export const PATCH_TYPE_PICTO: Readonly<Record<PatchType, PictoName>> = {
  chapter: KIND_PICTO.chapter,
  'mid-chapter': 'mi-chapitre',
  ptb: 'ptb',
  hotfix: 'hotfix',
  bugfix: NATURE_PICTO.fix,
  backend: 'backend',
};

export const ROLE_PICTO: Readonly<Record<RoleFilter, PictoName>> = {
  killer: KIND_PICTO.killer,
  survivor: KIND_PICTO.survivor,
  both: 'les-deux',
};

/** Puce « Toutes » d'une barre de filtres. */
export const ALL_PICTO: PictoName = 'tout';
