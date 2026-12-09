import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import type { ChangeLine } from '../../../core/api/contract';
import { COMMON_I18N } from '../../../core/i18n/common.i18n';
import { I18nService, injectMessages } from '../../../core/i18n/i18n';
import { displayedLines } from './change-lines';

/**
 * Lignes d'origine d'un bloc de note (ADR 0003), partout où un bloc est cité : carte, historique
 * et mentions de la fiche, étapes de l'état net. Contexte grisé, ligne-titre en gras, notes de
 * développeur étiquetées, profondeur d'indentation ; la ligne-titre qui répète `title` est omise.
 * L'hôte est le conteneur des lignes (`lang="en"`) ; seules la légende et l'étiquette sont
 * traduites.
 */
@Component({
  selector: 'app-lignes-note',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'app-notes', lang: 'en' },
  template: `
    @if (deferred()) {
      <p class="pr-legende app-differe" [attr.lang]="language()">{{ m().deferred }}</p>
    }
    @for (entry of entries(); track $index) {
      @if (entry.startsDevNote) {
        <p class="app-note__etiquette" [attr.lang]="language()">{{ m().devNote }}</p>
      }
      <p
        class="app-note"
        [class.app-note--contexte]="entry.line.status === 'context'"
        [class.app-note--titre]="entry.line.heading"
        [class.app-note--dev]="entry.line.devNote"
        [style.--app-profondeur]="entry.line.depth"
      >
        {{ entry.line.text }}
      </p>
    }
  `,
})
export class NoteLines {
  protected readonly language = inject(I18nService).language;
  protected readonly m = injectMessages(COMMON_I18N);

  readonly lines = input.required<readonly ChangeLine[]>();
  /** Nom déjà affiché au-dessus des lignes : une ligne-titre qui le répète est omise. */
  readonly title = input<string | null>(null);
  /** Bloc annoncé pour une version ultérieure : légende en tête. */
  readonly deferred = input(false);

  protected readonly entries = computed(() => displayedLines(this.lines(), this.title()));
}
