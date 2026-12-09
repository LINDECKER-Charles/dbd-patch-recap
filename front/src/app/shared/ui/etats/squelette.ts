import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { COMMON_I18N } from '../../../core/i18n/common.i18n';
import { injectMessages } from '../../../core/i18n/i18n';

/** Formes de squelette de la maquette. */
export type SkeletonShape = 'title' | 'line' | 'role' | 'card' | 'row' | 'hero';

const SHAPE_CLASS: Readonly<Record<SkeletonShape, string>> = {
  title: 'app-sq app-sq--titre',
  line: 'app-sq app-sq--ligne',
  role: 'app-sq app-sq--role',
  card: 'app-sq app-sq--carte',
  row: 'app-sq app-sq--rangee',
  hero: 'app-sq app-sq--heros',
};

/**
 * Chargement : formes grises muettes (`aria-hidden`), statiques sous `prefers-reduced-motion`,
 * et un texte d'état masqué pour les lecteurs d'écran (« Chargement du récap… »).
 */
@Component({
  selector: 'app-squelette',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'app-contents' },
  template: `
    <div class="app-squelette" aria-busy="true">
      <p class="sr-only" role="status">{{ resolvedLabel() }}</p>
      @for (shape of shapes(); track $index) {
        <div [class]="shapeClass[shape]" aria-hidden="true"></div>
      }
    </div>
  `,
})
export class Skeleton {
  protected readonly m = injectMessages(COMMON_I18N);
  protected readonly shapeClass = SHAPE_CLASS;

  readonly shapes = input<readonly SkeletonShape[]>(['title', 'line', 'card', 'card']);
  readonly label = input<string | null>(null);

  protected readonly resolvedLabel = computed(() => this.label() ?? this.m().loading);
}
