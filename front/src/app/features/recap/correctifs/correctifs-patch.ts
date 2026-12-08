import { NgTemplateOutlet } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  signal,
  type TemplateRef,
} from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { filter, switchMap } from 'rxjs';
import type { BugfixGroup } from '../../../core/api/contract';
import { type LoadState, loadedOf, toLoadState } from '../../../core/data/load-state';
import { PatchesService } from '../../../core/data/patches-service';
import { DOT } from '../../../core/format/format';
import { Formatter } from '../../../core/format/formatter';
import { COMMON_I18N } from '../../../core/i18n/common.i18n';
import { injectMessages } from '../../../core/i18n/i18n';
import { Labels } from '../../../core/labels/labels';
import { OfflineBanner } from '../../../shared/ui/etats/bandeau-hors-ligne';
import { ErrorState } from '../../../shared/ui/etats/etat-erreur';
import { Skeleton } from '../../../shared/ui/etats/squelette';
import { Glyph } from '../../../shared/ui/icone/icone';
import { RECAP_I18N } from '../recap.i18n';
import {
  bugfixSections,
  type FilteredBugfixSummary,
  type KeyRoles,
  type RecapCard,
  type RecapFilters,
} from '../recap-view';

/**
 * Correctifs d'un patch du récap (N3) : repliés, chargés à la première ouverture par
 * `GET /api/patches/{id}/bugfixes` (réseau d'abord, cache hors ligne), puis filtrés sur l'appareil.
 * Le compte du bouton vient du résumé du récap, par les mêmes règles de catégorie, d'élément et de
 * rôle que les blocs chargés : il ne change pas à l'ouverture.
 */
@Component({
  selector: 'app-correctifs-patch',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [NgTemplateOutlet, ErrorState, Glyph, OfflineBanner, Skeleton],
  host: { class: 'app-contents' },
  template: `
    <h3 class="app-correctifs__titre">
      <button
        class="app-repli"
        type="button"
        [attr.aria-controls]="panelId()"
        [attr.aria-expanded]="open()"
        (click)="toggle()"
      >
        <!-- prettier-ignore -->
        <span><span class="pr-version">{{ summary().patch.version }}</span>{{ dot }}<span [attr.lang]="name().isContent ? 'en' : null">{{ name().text }}</span></span>
        <span class="pr-section__compte"
          >{{ format.number(summary().count)
          }}<span class="sr-only">&nbsp;{{ common().fixNoun(summary().count) }}</span></span
        >
        <app-icone name="bas" />
      </button>
    </h3>
    <div class="app-cartes" [id]="panelId()" [hidden]="!open()">
      @if (open()) {
        @switch (state().status) {
          @case ('loading') {
            <app-squelette [shapes]="['card', 'card']" [label]="m().bugfixesLoading" />
          }
          @case ('error') {
            <app-etat-erreur [title]="m().bugfixesError" (retry)="load()" />
          }
          @default {
            <app-bandeau-hors-ligne [loaded]="loaded()" [subject]="m().bugfixesOfflineSubject" />
            @for (section of sections(); track section.topic) {
              <h4 class="pr-legende app-sous-titre">{{ labels.category(section.topic) }}</h4>
              @for (card of section.cards; track card.key) {
                <ng-container
                  [ngTemplateOutlet]="cardTemplate()"
                  [ngTemplateOutletContext]="{ $implicit: card }"
                />
              }
            } @empty {
              <p class="app-aide">{{ m().bugfixesNoMatch }}</p>
            }
          }
        }
      }
    </div>
  `,
  styles: `
    [hidden] {
      display: none !important;
    }

    .app-correctifs__titre {
      margin: 0;
    }
  `,
})
export class PatchBugfixes {
  private readonly patches = inject(PatchesService);
  protected readonly format = inject(Formatter);
  protected readonly labels = inject(Labels);
  protected readonly m = injectMessages(RECAP_I18N);
  protected readonly common = injectMessages(COMMON_I18N);
  protected readonly dot = DOT;

  readonly summary = input.required<FilteredBugfixSummary>();
  readonly name = input.required<{ text: string; isContent: boolean }>();
  readonly filters = input.required<RecapFilters>();
  /** Rôles des clés de facettes du récap : le rôle d'un correctif se juge sur ses clés. */
  readonly roles = input.required<KeyRoles>();
  /** Gabarit de carte de l'écran (liens, feuille « Note d'origine »). */
  readonly cardTemplate = input.required<TemplateRef<{ $implicit: RecapCard }>>();

  protected readonly open = signal(false);
  protected readonly panelId = computed(() => `recap-correctifs-${this.summary().patch.id}`);

  private readonly requests = signal(0);
  protected readonly state = toSignal(
    toObservable(this.requests).pipe(
      filter((count) => count > 0),
      switchMap(() => toLoadState(this.patches.bugfixes(this.summary().patch.id))),
    ),
    { initialValue: { status: 'loading' } as LoadState<BugfixGroup> },
  );

  protected readonly loaded = computed(() => loadedOf(this.state()));
  protected readonly sections = computed(() => {
    const loaded = this.loaded();
    return loaded === null ? [] : bugfixSections(loaded.data, this.filters(), this.roles());
  });

  /** Première ouverture, ou réouverture après un échec : (re)charge. */
  protected toggle(): void {
    const opening = !this.open();
    this.open.set(opening);
    if (opening && (this.requests() === 0 || this.state().status === 'error')) {
      this.load();
    }
  }

  protected load(): void {
    this.requests.update((count) => count + 1);
  }
}
