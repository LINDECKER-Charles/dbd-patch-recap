import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  linkedSignal,
} from '@angular/core';
import type { ElementKind, ImageRef } from '../../../core/api/contract';
import { PLACEHOLDER_SHAPE, PORTRAIT_KINDS } from '../../../core/labels/labels';
import { MediaUrl } from '../../../core/media/media-url';
import { initialsOf } from './initials';

/**
 * card : 56 px (CarteChangement) ; grid : 64 px ; small : 48 px (listes, résultats, galerie) ;
 * chip : 24 px (puce d'un élément choisi).
 */
export type IconSize = 'card' | 'grid' | 'small' | 'chip';

const PIXELS: Readonly<Record<IconSize, number>> = { card: 56, grid: 64, small: 48, chip: 24 };

/**
 * IconeElement de la charte. Sans image (Q10, add-ons, objets, offrandes) ou en cas d'échec de
 * chargement, l'emplacement vide de la famille porte deux initiales : l'interface est complète
 * sans aucune image et ne retente jamais une image en échec.
 */
@Component({
  selector: 'app-icone-element',
  changeDetection: ChangeDetectionStrategy.OnPush,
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
  /** Vrai quand le nom est écrit à côté : image muette. Faux : l'image porte le nom. */
  readonly decorative = input(true);

  protected readonly src = computed(() => this.media.resolve(this.image()));
  protected readonly failed = linkedSignal({ source: this.src, computation: () => false });
  protected readonly pixels = computed(() => PIXELS[this.size()]);
  protected readonly initials = computed(() => initialsOf(this.name()));

  protected readonly imageClass = computed(() => {
    const classes = ['pr-icone'];
    if (this.size() === 'card') classes.push('pr-change__icone');
    if (this.size() === 'small') classes.push('pr-icone--petite');
    if (this.size() === 'chip') classes.push('app-icone--puce');
    if (PORTRAIT_KINDS.has(this.kind())) classes.push('pr-icone--portrait');
    if (this.selected()) classes.push('pr-icone--choisie');
    return classes.join(' ');
  });

  protected readonly placeholderClass = computed(() => {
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
