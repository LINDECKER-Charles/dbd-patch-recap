import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  linkedSignal,
} from '@angular/core';
import type { ElementKind, ImageRef } from '../../../core/api/contract';
import { PLACEHOLDER_SHAPE, PORTRAIT_KINDS, VIEW_KINDS } from '../../../core/labels/labels';
import { MediaUrl } from '../../../core/media/media-url';
import { Picto } from '../picto/picto';
import { KIND_PICTO } from '../picto/pictos';

/**
 * card : 56 px (CarteChangement) ; grid : 64 px ; small : 48 px (listes, résultats, galerie) ;
 * chip : 24 px (puce d'un élément choisi).
 */
export type IconSize = 'card' | 'grid' | 'small' | 'chip';

const PIXELS: Readonly<Record<IconSize, number>> = { card: 56, grid: 64, small: 48, chip: 24 };

/**
 * IconeElement de la charte. Toujours une icône : l'image de l'élément (règle Icône de l'API), et
 * sans image (Q10, rien dans le fonds) ou en cas d'échec de chargement, le pictogramme de la
 * famille dans sa forme (ADR 0011). Une image que l'API marque `framed` (glyphe du jeu sans cadre,
 * image prêtée par le propriétaire ; ADR 0013) s'affiche dans cette même forme. Une image en échec
 * n'est jamais retentée.
 */
@Component({
  selector: 'app-icone-element',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Picto],
  host: { class: 'app-contents' },
  templateUrl: './icone-element.html',
})
export class ElementIcon {
  private readonly media = inject(MediaUrl);

  readonly kind = input.required<ElementKind>();
  readonly name = input.required<string>();
  readonly image = input<ImageRef | null>(null);
  readonly size = input<IconSize>('grid');
  readonly selected = input(false);
  /** Vrai quand le nom est écrit à côté : icône muette. Faux : l'icône porte le nom. */
  readonly decorative = input(true);

  protected readonly src = computed(() => this.media.resolve(this.image()));
  protected readonly failed = linkedSignal({ source: this.src, computation: () => false });
  protected readonly shown = computed(() => (this.failed() ? null : this.src()));
  /** Image dans la forme de la famille (glyphe ou image prêtée), plutôt que seule. */
  protected readonly framed = computed(() => this.image()?.framed === true);
  protected readonly pixels = computed(() => PIXELS[this.size()]);
  protected readonly picto = computed(() => KIND_PICTO[this.kind()]);

  protected readonly imageClass = computed(() => {
    const classes = ['pr-icone'];
    if (this.size() === 'card') classes.push('pr-change__icone');
    if (this.size() === 'small') classes.push('pr-icone--petite');
    if (this.size() === 'chip') classes.push('app-icone--puce');
    if (PORTRAIT_KINDS.has(this.kind())) classes.push('pr-icone--portrait');
    if (VIEW_KINDS.has(this.kind())) classes.push('pr-icone--vue');
    if (this.selected()) classes.push('pr-icone--choisie');
    return classes.join(' ');
  });

  /** Forme de la famille : porte le pictogramme, ou l'image marquée `framed`. */
  protected readonly frameClass = computed(() => {
    const classes = ['pr-vide', `pr-vide--${PLACEHOLDER_SHAPE[this.kind()]}`];
    if (this.size() === 'card') classes.push('pr-change__icone', 'pr-vide--carte');
    if (this.size() === 'small') classes.push('pr-vide--petite');
    if (this.size() === 'chip') classes.push('app-icone--puce');
    if (this.selected()) classes.push('pr-icone--choisie');
    return classes.join(' ');
  });

  protected onError(): void {
    this.failed.set(true);
  }
}
