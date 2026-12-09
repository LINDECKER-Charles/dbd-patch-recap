import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/** Glyphes d'interface de la maquette (viewBox 12, trait 1,5, currentColor). */
export type GlyphName =
  | 'lien'
  | 'loupe'
  | 'retour'
  | 'chevron'
  | 'bas'
  | 'recap'
  | 'chrono'
  | 'calendrier'
  | 'hors-ligne'
  | 'reglages'
  | 'filtres'
  | 'fermer';

/** Glyphe décoratif : le sens est toujours porté par un libellé voisin. */
@Component({
  selector: 'app-icone',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'app-contents' },
  template: `
    <svg
      class="app-ico"
      viewBox="0 0 12 12"
      aria-hidden="true"
      focusable="false"
      fill="none"
      stroke="currentColor"
      stroke-width="1.5"
      stroke-linecap="square"
    >
      @switch (name()) {
        @case ('lien') {
          <path d="M5 1.5H1.5v9h9V7" />
          <path d="M7 1.5h3.5V5M10.5 1.5L5.5 6.5" />
        }
        @case ('loupe') {
          <circle cx="5" cy="5" r="3.6" />
          <path d="M7.8 7.8l3.2 3.2" />
        }
        @case ('retour') {
          <path d="M7.5 1.5L3 6l4.5 4.5" />
        }
        @case ('chevron') {
          <path d="M4.5 1.5L9 6l-4.5 4.5" />
        }
        @case ('bas') {
          <path d="M1.5 4.5L6 9l4.5-4.5" />
        }
        @case ('recap') {
          <path d="M1.5 2h9M1.5 6h9M1.5 10h5.5" />
        }
        @case ('chrono') {
          <circle cx="6" cy="6" r="4.6" />
          <path d="M6 3.2V6l2 1.4" />
        }
        @case ('calendrier') {
          <rect x="1.5" y="2.5" width="9" height="8" />
          <path d="M1.5 5h9M4 1v3M8 1v3" />
        }
        @case ('hors-ligne') {
          <path
            d="M1 4.2a7 7 0 0 1 10 0M2.8 6.2a4.4 4.4 0 0 1 6.4 0M4.7 8.2a1.8 1.8 0 0 1 2.6 0M1.5 1.5l9 9"
          />
        }
        @case ('reglages') {
          <path d="M1.5 3h9M1.5 9h9" />
          <path d="M4 1.5v3M8 7.5v3" />
        }
        @case ('filtres') {
          <path d="M1.5 2h9L7 6.5v3.5l-2 1V6.5z" />
        }
        @case ('fermer') {
          <path d="M2 2l8 8M10 2l-8 8" />
        }
      }
    </svg>
  `,
})
export class Glyph {
  readonly name = input.required<GlyphName>();
}
