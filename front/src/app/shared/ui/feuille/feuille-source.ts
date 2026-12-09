import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import type { SourceRef } from '../../../core/api/contract';
import { COMMON_I18N } from '../../../core/i18n/common.i18n';
import { injectMessages } from '../../../core/i18n/i18n';
import { SourceReference } from '../reference-source/reference-source';
import { Sheet } from './feuille';

/** Contenu de la feuille : la source et, si l'écran l'a, le texte d'origine du bloc. */
export interface ArchivedSource {
  readonly source: SourceRef;
  readonly quote?: string | null;
}

/**
 * E8 — Feuille « Note d'origine », ouverte quand la note d'une source n'est plus en ligne : bloc
 * `pr-ref` avec « Copie archivée le … » à la place du lien. Récap, état net et fiche élément.
 */
@Component({
  selector: 'app-feuille-source',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Sheet, SourceReference],
  host: { class: 'app-contents' },
  template: `
    <app-feuille
      [open]="content() !== null"
      [title]="m().sourceSheetTitle"
      (closed)="closed.emit()"
    >
      @if (content(); as current) {
        <app-reference-source
          [source]="current.source"
          variant="block"
          [quote]="current.quote ?? null"
        />
      }
    </app-feuille>
  `,
})
export class SourceSheet {
  protected readonly m = injectMessages(COMMON_I18N);

  /** Source à montrer ; null ferme la feuille. */
  readonly content = input<ArchivedSource | null>(null);

  /** La feuille est fermée (geste, bouton, Échap) : remettre `content` à null. */
  readonly closed = output<void>();
}

/** Texte d'origine d'un bloc, une ligne par ligne de note, pour la citation de la feuille. */
export function quoteOf(lines: readonly { text: string }[]): string | null {
  const text = lines.map((line) => line.text).join('\n');
  return text.trim() === '' ? null : text;
}
