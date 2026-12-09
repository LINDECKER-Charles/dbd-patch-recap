import { DOT } from '../../core/format/format';
import { defineMessages } from '../../core/i18n/messages';

/** Textes de l'écran Chronologie (spec front §2.2). */
export const CHRONOLOGIE_I18N = defineMessages('chronologie', {
  fr: {
    title: 'Chronologie',
    filterType: 'Type de patch',
    ptbHidden: `${DOT}PTB masquées`,
    ptbIncluded: (count: string) => ` dont ${count} PTB`,
    lastGameMarker: 'Votre dernière partie',
    incompleteMarker: 'Notes incomplètes',
    incompleteHelp:
      "Avant cette limite, Steam ne publiait qu'un résumé des patchs : le détail des changements manque.",
    loading: 'Chargement de la chronologie…',
    errorTitle: "La chronologie n'a pas pu être chargée.",
    offlineSubject: 'chronologie enregistrée',
    empty: "Aucun patch n'a encore été publié.",
    emptyFilters: 'Aucun patch ne correspond à ces filtres.',
  },
  en: {
    title: 'Timeline',
    filterType: 'Patch type',
    ptbHidden: `${DOT}PTBs hidden`,
    ptbIncluded: (count: string) => ` including ${count} PTB`,
    lastGameMarker: 'Your last game',
    incompleteMarker: 'Incomplete notes',
    incompleteHelp:
      'Before this point, Steam only published a summary of each patch: the detailed changes are missing.',
    loading: 'Loading the timeline…',
    errorTitle: 'The timeline could not be loaded.',
    offlineSubject: 'timeline saved',
    empty: 'No patch has been released yet.',
    emptyFilters: 'No patch matches these filters.',
  },
});
