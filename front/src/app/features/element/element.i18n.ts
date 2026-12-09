import type { ElementKind } from '../../core/api/contract';
import { plural } from '../../core/format/format';
import { KIND_FORMS } from '../../core/labels/labels';
import { defineMessages } from '../../core/i18n/messages';

/** Textes de la fiche élément (spec front §2.4). */
export const ELEMENT_I18N = defineMessages('element', {
  fr: {
    barTitle: 'Fiche',
    availableSince: 'Disponible depuis le',
    changesSinceLastGame: (n: number) =>
      plural(
        n,
        'fr',
        'changement depuis votre dernière partie',
        'changements depuis votre dernière partie',
      ),
    editsInPeriod: (n: number) =>
      plural(n, 'fr', 'modification sur la période', 'modifications sur la période'),
    editsSinceLastGame: (n: number) =>
      plural(
        n,
        'fr',
        'modification depuis votre dernière partie',
        'modifications depuis votre dernière partie',
      ),
    seeNetStateSinceLastGame: "Voir l'état net depuis ma dernière partie",
    seeNetStateForPeriod: "Voir l'état net sur la période",
    seeChangesSinceLastGame: 'Voir ses changements depuis ma dernière partie',
    noChangeSinceLastGame: 'Aucun changement depuis votre dernière partie',
    childKind: (kind: ElementKind, count: number) => plural(count, 'fr', ...KIND_FORMS.fr[kind]),
    owner: 'Propriétaire',
    formerNames: 'Anciens noms',
    formerNameUntil: (date: string, version: string) => `jusqu'au ${date} (version ${version})`,
    officialSummary: 'Présentation',
    officialSummarySource: 'Résumé du site officiel',
    currentState: 'État actuel',
    currentSince: (version: string) => `depuis ${version}`,
    history: 'Historique',
    historyEmpty: (version: string) => `Aucun changement documenté depuis ${version}.`,
    historyAllPtb: 'Seules des PTB ont touché cet élément.',
    showPtb: (n: number) => `Afficher les PTB (${n})`,
    hidePtb: 'Masquer les PTB',
    newEntry: 'Nouveau',
    lastGameMarker: 'Votre dernière partie',
    periodStartMarker: 'Début de la période',
    mentions: 'Cité dans les correctifs',
    mentionNoun: (n: number) => plural(n, 'fr', 'correctif', 'correctifs'),
    loading: 'Chargement de la fiche…',
    errorTitle: "La fiche n'a pas pu être chargée.",
    notFound: 'Cet élément est introuvable.',
    backToSearch: 'Retour à la recherche',
    notSaved: "Cette fiche n'est pas enregistrée sur l'appareil.",
    offlineSubject: 'fiche enregistrée',
  },
  en: {
    barTitle: 'Element',
    availableSince: 'Available since',
    changesSinceLastGame: (n: number) =>
      plural(n, 'en', 'change since your last game', 'changes since your last game'),
    editsInPeriod: (n: number) =>
      plural(n, 'en', 'modification in this period', 'modifications in this period'),
    editsSinceLastGame: (n: number) =>
      plural(n, 'en', 'modification since your last game', 'modifications since your last game'),
    seeNetStateSinceLastGame: 'See the net state since my last game',
    seeNetStateForPeriod: 'See the net state for this period',
    seeChangesSinceLastGame: 'See its changes since my last game',
    noChangeSinceLastGame: 'No change since your last game',
    childKind: (kind: ElementKind, count: number) => plural(count, 'en', ...KIND_FORMS.en[kind]),
    owner: 'Owner',
    formerNames: 'Former names',
    formerNameUntil: (date: string, version: string) => `until ${date} (version ${version})`,
    officialSummary: 'Overview',
    officialSummarySource: 'Summary from the official website',
    currentState: 'Current state',
    currentSince: (version: string) => `since ${version}`,
    history: 'History',
    historyEmpty: (version: string) => `No documented change since ${version}.`,
    historyAllPtb: 'Only PTBs have changed this element.',
    showPtb: (n: number) => `Show PTBs (${n})`,
    hidePtb: 'Hide PTBs',
    newEntry: 'New',
    lastGameMarker: 'Your last game',
    periodStartMarker: 'Start of the period',
    mentions: 'Mentioned in fixes',
    mentionNoun: (n: number) => plural(n, 'en', 'fix', 'fixes'),
    loading: 'Loading the element…',
    errorTitle: 'The element could not be loaded.',
    notFound: 'This element cannot be found.',
    backToSearch: 'Back to search',
    notSaved: 'This element is not saved on the device.',
    offlineSubject: 'element saved',
  },
});
