import { DOCUMENT } from '@angular/common';
import { inject, Injectable, type Signal, signal } from '@angular/core';

/** Coupure « bureau » de la charte (app.scss : `@media (min-width: 1024px)`). */
export const WIDE_QUERY = '(min-width: 1024px)';

/**
 * Largeur d'écran pour ce que le CSS seul ne peut décider (nombre d'éléments rendus). Le CSS reste
 * la source de la mise en page ; ce signal suit la même coupure.
 */
@Injectable({ providedIn: 'root' })
export class Viewport {
  /** Vrai à partir de 1024 px. Faux sans `matchMedia` (rendu serveur, tests). */
  readonly wide: Signal<boolean>;

  constructor() {
    const query = inject(DOCUMENT).defaultView?.matchMedia?.(WIDE_QUERY) ?? null;
    const wide = signal(query?.matches ?? false);
    query?.addEventListener('change', (event) => wide.set(event.matches));
    this.wide = wide.asReadonly();
  }
}
