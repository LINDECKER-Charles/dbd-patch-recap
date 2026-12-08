import { NBSP } from '../../../core/format/format';
import { defineMessages } from '../../../core/i18n/messages';

/**
 * Textes propres à la galerie de filtres : la part d'une rangée qui n'a que des correctifs, l'aide
 * de la zone de sélection vide. Les textes communs (« Filtrer par », « Tout effacer »…) restent
 * dans COMMON_I18N.
 */
export const GALERIE_I18N = defineMessages('galerie', {
  fr: {
    fixOnlyMarker: 'Correctifs seuls',
    /** `alone` : la rangée n'a aucun élément changé, le compte n'est pas un complément. */
    fixOnlyCount: (count: string, alone: boolean) =>
      `${alone ? '' : `+${NBSP}`}${count} avec correctifs seuls`,
    selectionHint: 'Choisissez un portrait ou une icône pour filtrer',
  },
  en: {
    fixOnlyMarker: 'Fixes only',
    fixOnlyCount: (count: string, alone: boolean) => `${alone ? '' : '+ '}${count} with fixes only`,
    selectionHint: 'Choose a portrait or an icon to filter',
  },
});
