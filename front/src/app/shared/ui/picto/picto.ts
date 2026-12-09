import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { PICTO_PATHS, type PictoName } from './picto-paths';

/**
 * Pictogramme maison (charte, `Pictogramme`) : toujours décoratif, le sens est porté par un
 * libellé voisin ou par le nom accessible de son conteneur. Taille et trait viennent du contexte
 * (`.pr-picto` et ses variantes) ; le trait ne grossit pas avec le pictogramme.
 */
@Component({
  selector: 'app-picto',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'app-contents' },
  template: `
    <svg class="pr-picto" viewBox="0 0 24 24" aria-hidden="true" focusable="false">
      <path [attr.d]="path()" vector-effect="non-scaling-stroke" />
    </svg>
  `,
})
export class Picto {
  readonly name = input.required<PictoName>();

  protected readonly path = computed(() => PICTO_PATHS[this.name()]);
}
