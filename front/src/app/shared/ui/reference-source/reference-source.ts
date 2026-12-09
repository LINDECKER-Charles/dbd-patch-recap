import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import type { SourceRef } from '../../../core/api/contract';
import { DOT } from '../../../core/format/format';
import { Formatter } from '../../../core/format/formatter';
import { COMMON_I18N } from '../../../core/i18n/common.i18n';
import { injectMessages } from '../../../core/i18n/i18n';
import { Glyph } from '../icone/icone';
import { isSourceLive, PATH_SEPARATOR, sourcePathLabel } from './source-label';

/**
 * ReferenceSource de la charte (F9).
 * - `link` : lien court « 10.3.0 · Survivor Perks » vers la note d'origine ; note hors ligne :
 *   bouton qui demande l'ouverture de la copie archivée (`archivedRequested`).
 * - `block` : bloc `pr-ref` complet (chemin, citation, lien ou « Copie archivée le … », méta).
 */
@Component({
  selector: 'app-reference-source',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Glyph],
  host: { class: 'app-contents' },
  templateUrl: './reference-source.html',
})
export class SourceReference {
  private readonly format = inject(Formatter);
  protected readonly m = injectMessages(COMMON_I18N);
  protected readonly dot = DOT;

  readonly source = input.required<SourceRef>();
  readonly variant = input<'link' | 'block'>('link');
  /** Nom de l'élément déjà affiché : le lien court ne le répète pas. */
  readonly elementName = input<string | null>(null);
  /** Texte d'origine cité dans le bloc. */
  readonly quote = input<string | null>(null);

  readonly archivedRequested = output<SourceRef>();

  protected readonly live = computed(() => isSourceLive(this.source()));
  protected readonly shortPath = computed(() => sourcePathLabel(this.source(), this.elementName()));
  protected readonly fullPath = computed(() => this.source().sectionPath.join(PATH_SEPARATOR));
  protected readonly archivedLabel = computed(() =>
    this.m().sourceArchived(this.format.timestamp(this.source().archivedAt)),
  );
  protected readonly metaLabel = computed(() =>
    this.m().sourceMeta(
      this.format.timestamp(this.source().publishedAt),
      this.format.timestamp(this.source().archivedAt),
    ),
  );
}
