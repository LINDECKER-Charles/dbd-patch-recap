import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  linkedSignal,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import type { ElementKind, PatchSummary } from '../../../core/api/contract';
import { DOT } from '../../../core/format/format';
import { Formatter } from '../../../core/format/formatter';
import { COMMON_I18N } from '../../../core/i18n/common.i18n';
import { I18nService, injectMessages } from '../../../core/i18n/i18n';
import { Labels } from '../../../core/labels/labels';
import { type AppLink, AppLinks } from '../../../core/navigation/app-links';
import { MediaUrl } from '../../../core/media/media-url';
import { PatchTag } from '../etiquette-patch/etiquette-patch';
import { highlights, patchCounts, topCategories } from './patch-summary';

/**
 * ElementChronologie de la charte (UC2). L'hôte est le `<li class="pr-chrono__item">` lui-même,
 * enfant direct de `<ol class="pr-chrono">` : `<li app-element-chronologie [patch]="…"></li>`.
 * Toute la ligne ouvre le détail du patch (lien étiré sur le titre).
 */
@Component({
  // Hôte natif : un `<li>` doit rester l'enfant direct de la liste.
  // eslint-disable-next-line @angular-eslint/component-selector
  selector: 'li[app-element-chronologie]',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, PatchTag],
  host: {
    class: 'pr-chrono__item',
    '[class.pr-chrono__item--chapitre]': "patch().type === 'chapter'",
    '[class.pr-chrono__item--ptb]': "patch().type === 'ptb'",
  },
  templateUrl: './element-chronologie.html',
})
export class TimelineItem {
  private readonly labels = inject(Labels);
  private readonly format = inject(Formatter);
  private readonly links = inject(AppLinks);
  private readonly media = inject(MediaUrl);
  private readonly language = inject(I18nService).language;
  private readonly m = injectMessages(COMMON_I18N);

  readonly patch = input.required<PatchSummary>();
  /** Par défaut : détail du patch dans l'onglet courant. */
  readonly link = input<AppLink | null>(null);

  protected readonly resolvedLink = computed(
    () => this.link() ?? this.links.patch(this.patch().id),
  );
  protected readonly name = computed(() => this.labels.patchName(this.patch()));
  protected readonly date = computed(() => this.format.date(this.patch().date));
  protected readonly keyart = computed(() =>
    this.patch().type === 'chapter' ? this.media.resolve(this.patch().keyart) : null,
  );
  /** Une key art en échec est omise, sans nouvel essai. */
  protected readonly keyartFailed = linkedSignal({ source: this.keyart, computation: () => false });
  protected readonly summary = computed(() => {
    const patch = this.patch();
    const m = this.m();
    if (patch.type === 'ptb') {
      return m.ptbHiddenSummary;
    }
    const changes = patchCounts(patch, (value) => this.format.number(value), m).join(DOT);
    if (patch.type === 'chapter') {
      const facts = highlights(patch).map(({ kind, count }) => this.highlightLabel(kind, count));
      return facts.length === 0 ? changes : `${capitalize(facts.join(', '))}${DOT}${changes}`;
    }
    const { keys, truncated } = topCategories(patch.categories);
    if (keys.length === 0) {
      return changes;
    }
    const lang = this.language();
    const names = keys.map((key) => this.labels.category(key).toLocaleLowerCase(lang));
    return `${changes}${DOT}${names.join(', ')}${truncated ? '…' : ''}`;
  });

  private highlightLabel(kind: ElementKind, count: number): string {
    const m = this.m();
    const noun =
      kind === 'killer'
        ? m.newKiller(count)
        : kind === 'survivor'
          ? m.newSurvivor(count)
          : kind === 'map'
            ? m.newMap(count)
            : m.newPerk(count);
    return count === 1 ? noun : `${this.format.number(count)} ${noun}`;
  }
}

function capitalize(text: string): string {
  return text.charAt(0).toLocaleUpperCase() + text.slice(1);
}
