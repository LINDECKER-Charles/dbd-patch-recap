import { NBSP, plural } from '../../core/format/format';
import { defineMessages } from '../../core/i18n/messages';

/** Textes de l'écran Recherche (spec front §2.6). */
export const RECHERCHE_I18N = defineMessages('recherche', {
  fr: {
    title: 'Recherche',
    elementsHeading: 'Éléments',
    changesHeading: 'Changements',
    patchesHeading: 'Patchs',
    elementNoun: (n: number) => plural(n, 'fr', 'élément', 'éléments'),
    /** Suivi du nom (en anglais) qui a trouvé l'élément. */
    formerly: 'anciennement',
    showAllElements: 'Afficher tous les éléments',
    showMore: 'Afficher plus',
    minLength: (n: number) => `Saisissez au moins ${n}${NBSP}caractères.`,
    noResult: (term: string) =>
      `Aucun élément ne correspond à «${NBSP}${term}${NBSP}». Vérifiez l'orthographe ou essayez un ancien nom.`,
    loading: 'Recherche en cours…',
    errorTitle: "La recherche n'a pas pu aboutir.",
    offline: `Hors ligne${NBSP}: la recherche nécessite une connexion.`,
    recentHeading: 'Recherches récentes',
    clearRecent: "Effacer l'historique",
  },
  en: {
    title: 'Search',
    elementsHeading: 'Elements',
    changesHeading: 'Changes',
    patchesHeading: 'Patches',
    elementNoun: (n: number) => plural(n, 'en', 'element', 'elements'),
    formerly: 'formerly',
    showAllElements: 'Show all elements',
    showMore: 'Show more',
    minLength: (n: number) => `Type at least ${n} characters.`,
    noResult: (term: string) =>
      `No element matches “${term}”. Check the spelling or try a former name.`,
    loading: 'Searching…',
    errorTitle: 'The search could not be completed.',
    offline: 'Offline: search requires a connection.',
    recentHeading: 'Recent searches',
    clearRecent: 'Clear history',
  },
});
