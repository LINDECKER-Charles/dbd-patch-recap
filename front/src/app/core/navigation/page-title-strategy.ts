import { effect, inject, Injectable } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { type RouterStateSnapshot, TitleStrategy } from '@angular/router';
import { COMMON_I18N } from '../i18n/common.i18n';
import { I18nService } from '../i18n/i18n';
import { defineMessages } from '../i18n/messages';

/** Titres de document par écran ; la clé est la propriété `title` de la route. */
export const PAGE_TITLES_I18N = defineMessages('page-titles', {
  fr: {
    recap: 'Récap',
    chronologie: 'Chronologie',
    patch: 'Patch',
    element: 'Fiche',
    etatNet: 'État net',
    recherche: 'Recherche',
    reglages: 'Réglages',
  },
  en: {
    recap: 'Recap',
    chronologie: 'Timeline',
    patch: 'Patch',
    element: 'Element',
    etatNet: 'Net state',
    recherche: 'Search',
    reglages: 'Settings',
  },
});

export type PageTitleKey = keyof typeof PAGE_TITLES_I18N.messages.fr;

/**
 * « {écran} — DBD Patch Recap », traduit et remis à jour au changement de langue. Une page qui
 * connaît un titre plus précis (nom d'élément) peut le poser ensuite par `Title`.
 */
@Injectable({ providedIn: 'root' })
export class PageTitleStrategy extends TitleStrategy {
  private readonly title = inject(Title);
  private readonly i18n = inject(I18nService);
  private readonly common = this.i18n.register(COMMON_I18N);
  private readonly titles = this.i18n.register(PAGE_TITLES_I18N);
  private lastKey: string | undefined;

  constructor() {
    super();
    // Rejoue le dernier titre quand la langue change (apply lit les dictionnaires).
    effect(() => this.apply(this.lastKey));
  }

  override updateTitle(snapshot: RouterStateSnapshot): void {
    this.lastKey = this.buildTitle(snapshot);
    this.apply(this.lastKey);
  }

  private apply(key: string | undefined): void {
    const messages = this.titles() as Readonly<Record<string, string>>;
    const screen = key !== undefined ? messages[key] : undefined;
    this.title.setTitle(
      screen === undefined ? this.common().appName : this.common().documentTitle(screen),
    );
  }
}
