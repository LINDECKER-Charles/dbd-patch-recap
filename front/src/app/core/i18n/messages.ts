import type { Language } from '../preferences/preferences';

/** Une entrée de dictionnaire : un texte, ou une fonction pour les paramètres et les pluriels. */
// eslint-disable-next-line @typescript-eslint/no-explicit-any
export type MessageValue = string | ((...args: any[]) => string);
export type Messages = Readonly<Record<string, MessageValue>>;

/** Dictionnaire typé d'une feature : l'anglais doit reprendre exactement les clés du français. */
export interface MessageCatalog<T extends Messages> {
  readonly namespace: string;
  readonly messages: Readonly<Record<Language, T>>;
}

/**
 * Déclare un dictionnaire. Le type vient du français ; l'anglais est vérifié contre lui (clé
 * manquante, clé en trop ou signature différente : erreur de compilation).
 */
export function defineMessages<T extends Messages>(
  namespace: string,
  messages: { readonly fr: T; readonly en: NoInfer<T> },
): MessageCatalog<T> {
  return { namespace, messages };
}
