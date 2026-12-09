import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { Formatter } from '../../../core/format/formatter';

/**
 * EnTeteCategorie de la charte. Le compte visible est complété d'un texte masqué (« 12
 * changements ») pour ne pas se lire comme un nombre sans contexte.
 */
@Component({
  selector: 'app-en-tete-categorie',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'app-contents' },
  template: `
    <header class="pr-section">
      @if (level() === 2) {
        <h2 class="pr-section__titre" [id]="headingId()">{{ title() }}</h2>
      } @else {
        <h3 class="pr-section__titre" [id]="headingId()">{{ title() }}</h3>
      }
      @let total = count();
      @if (total !== null) {
        <span class="pr-section__compte"
          >{{ format.number(total) }}<span class="sr-only">&nbsp;{{ countNoun() }}</span></span
        >
      }
    </header>
  `,
})
export class CategoryHeader {
  protected readonly format = inject(Formatter);

  readonly title = input.required<string>();
  readonly count = input<number | null>(null);
  /** Nom accordé au compte, lu par les lecteurs d'écran (« changements », « compétences »). */
  readonly countNoun = input('');
  readonly level = input<2 | 3>(2);
  /** Pour `aria-labelledby` de la section englobante. */
  readonly headingId = input<string | null>(null);
}
