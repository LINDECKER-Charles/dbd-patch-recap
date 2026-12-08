import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import type { Loaded } from '../../../core/data/network-first';
import { Formatter } from '../../../core/format/formatter';
import { COMMON_I18N } from '../../../core/i18n/common.i18n';
import { injectMessages } from '../../../core/i18n/i18n';
import { Glyph } from '../icone/icone';

/**
 * Bandeau d'état sous la barre, rendu seulement s'il y a quelque chose à dire.
 * - `loaded` + `subject` : donnée servie depuis le cache. API injoignable : « Hors ligne : récap
 *   enregistré le 3 déc. 2026. » avec le glyphe ; après une erreur serveur : « Données enregistrées
 *   le … », sans glyphe. Rien pour une donnée réseau.
 * - `message` : texte hors ligne fixe de l'écran (Recherche, sans donnée enregistrée).
 */
@Component({
  selector: 'app-bandeau-hors-ligne',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Glyph],
  host: { class: 'app-contents' },
  template: `
    @if (notice(); as shown) {
      <p class="app-bandeau" role="status">
        @if (shown.offline) {
          <app-icone name="hors-ligne" />
        }
        {{ shown.text }}
      </p>
    }
  `,
})
export class OfflineBanner {
  private readonly format = inject(Formatter);
  private readonly m = injectMessages(COMMON_I18N);

  readonly loaded = input<Loaded<unknown> | null>(null);
  /** Ce qui a été enregistré, dans la phrase « Hors ligne : {subject} le {date}. ». */
  readonly subject = input('');
  readonly message = input<string | null>(null);

  protected readonly notice = computed(() => {
    const loaded = this.loaded();
    if (loaded !== null) {
      if (loaded.origin !== 'cache') return null;
      const date = this.format.timestamp(loaded.savedAt);
      return loaded.offline
        ? { offline: true, text: this.m().offline(this.subject(), date) }
        : { offline: false, text: this.m().staleData(date) };
    }
    const message = this.message();
    return message === null ? null : { offline: true, text: message };
  });
}
