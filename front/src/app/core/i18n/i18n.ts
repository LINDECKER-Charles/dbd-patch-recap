import { DOCUMENT } from '@angular/common';
import { computed, effect, inject, Injectable, type Signal } from '@angular/core';
import { type Language, LANGUAGES, Preferences } from '../preferences/preferences';
import type { MessageCatalog, Messages } from './messages';

/**
 * Langue de l'interface et registre des dictionnaires. Chaque feature enregistre le sien depuis
 * son propre fichier `<feature>.i18n.ts` : aucune liste centrale à modifier.
 *
 * Seule l'interface est traduite. Noms d'éléments, noms de patchs et texte des notes restent en
 * anglais d'origine, balisés `lang="en"` (ADR 0010).
 */
@Injectable({ providedIn: 'root' })
export class I18nService {
  private readonly preferences = inject(Preferences);
  private readonly document = inject(DOCUMENT);
  private readonly catalogs = new Map<string, MessageCatalog<Messages>>();

  /** Langue effective : préférence de l'appareil, sinon langue du navigateur, sinon français. */
  readonly language: Signal<Language> = computed(
    () =>
      this.preferences.current().language ?? detectLanguage(this.document.defaultView?.navigator),
  );

  constructor() {
    effect(() => {
      this.document.documentElement.lang = this.language();
    });
  }

  /** Enregistre un dictionnaire et renvoie ses textes dans la langue courante. */
  register<T extends Messages>(catalog: MessageCatalog<T>): Signal<T> {
    const known = this.catalogs.get(catalog.namespace);
    if (known !== undefined && known !== catalog) {
      throw new Error(`Espace de traduction déjà enregistré : ${catalog.namespace}`);
    }
    this.catalogs.set(catalog.namespace, catalog);
    return computed(() => catalog.messages[this.language()]);
  }

  /** Choix explicite de l'utilisateur ; null revient à la langue du navigateur. */
  setLanguage(language: Language | null): void {
    this.preferences.setLanguage(language);
  }

  /** Dictionnaires enregistrés, pour les contrôles de complétude. */
  registered(): readonly MessageCatalog<Messages>[] {
    return [...this.catalogs.values()];
  }
}

/** À appeler dans un contexte d'injection (champ de composant, constructeur). */
export function injectMessages<T extends Messages>(catalog: MessageCatalog<T>): Signal<T> {
  return inject(I18nService).register(catalog);
}

export function detectLanguage(
  navigator: Pick<Navigator, 'languages' | 'language'> | undefined,
): Language {
  const candidates = navigator?.languages?.length
    ? navigator.languages
    : [navigator?.language ?? ''];
  for (const candidate of candidates) {
    const base = candidate.toLowerCase().split('-')[0] as Language;
    if (LANGUAGES.includes(base)) {
      return base;
    }
  }
  return 'fr';
}
