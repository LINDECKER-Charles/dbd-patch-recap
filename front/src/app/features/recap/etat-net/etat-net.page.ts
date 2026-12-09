import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { IonContent } from '@ionic/angular';
import type { ElementKind } from '../../../core/api/contract';
import type { RecapQuery } from '../../../core/data/interval-query';
import { loadedOf, resourceLoadState } from '../../../core/data/load-state';
import { ElementsService } from '../../../core/data/elements-service';
import { isCivilDate } from '../../../core/format/format';
import { injectMessages } from '../../../core/i18n/i18n';
import { PLACEHOLDER_SHAPE } from '../../../core/labels/labels';
import { AppLinks } from '../../../core/navigation/app-links';
import { PageBar } from '../../../shared/layout/barre/barre';
import { OfflineBanner } from '../../../shared/ui/etats/bandeau-hors-ligne';
import { ErrorState } from '../../../shared/ui/etats/etat-erreur';
import { EmptyState } from '../../../shared/ui/etats/etat-vide';
import { Skeleton, type SkeletonShape } from '../../../shared/ui/etats/squelette';
import { NetStateView } from '../../../shared/ui/etat-net/etat-net';
import { type ArchivedSource, SourceSheet } from '../../../shared/ui/feuille/feuille-source';
import { RECAP_I18N } from '../recap.i18n';

const LOADING_SHAPES: readonly SkeletonShape[] = ['title', 'line', 'card', 'card'];
const VERSION_PATTERN = /^\d[0-9a-z.-]{0,31}$/i;

type RouteValue = string | null | undefined;

/** Paramètres de route et de requête de la page (noms : AppLinks). */
export interface NetRouteParams {
  readonly kind: RouteValue;
  readonly slug: RouteValue;
  readonly debut: RouteValue;
  readonly debutVersion: RouteValue;
  readonly fin: RouteValue;
  /** `1` : étapes PTB comprises, comme dans le récap d'où vient le lien. */
  readonly ptb: RouteValue;
}

export interface NetQuery {
  readonly kind: ElementKind;
  readonly slug: string;
  readonly interval: RecapQuery;
}

/** Requête d'état net ; null si l'élément ou la période manquent ou sont mal formés. */
export function netQuery(params: NetRouteParams): NetQuery | null {
  const { kind, slug, debut, debutVersion, fin } = params;
  if (!kind || !(kind in PLACEHOLDER_SHAPE) || !slug) {
    return null;
  }
  const to = isCivilDate(fin) ? fin : undefined;
  const includePtb = params.ptb === '1';
  if (isCivilDate(debut)) {
    return { kind: kind as ElementKind, slug, interval: { from: debut, to, includePtb } };
  }
  if (debutVersion && VERSION_PATTERN.test(debutVersion)) {
    return {
      kind: kind as ElementKind,
      slug,
      interval: { fromVersion: debutVersion, to, includePtb },
    };
  }
  return null;
}

function sameNetQuery(a: NetQuery | null, b: NetQuery | null): boolean {
  return (
    a === b ||
    (a !== null &&
      b !== null &&
      a.kind === b.kind &&
      a.slug === b.slug &&
      a.interval.from === b.interval.from &&
      a.interval.fromVersion === b.interval.fromVersion &&
      a.interval.to === b.interval.to &&
      a.interval.includePtb === b.interval.includePtb)
  );
}

/**
 * E5 — État net d'un élément (F2, ADR 0006) : `etat-net/:kind/:slug?debut=&fin=&ptb=`. Avant /
 * après (textes live) et étapes ordonnées, PTB comprises avec `ptb=1` ; un côté sans texte complet
 * dit pourquoi.
 */
@Component({
  selector: 'app-etat-net-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    IonContent,
    RouterLink,
    PageBar,
    NetStateView,
    Skeleton,
    ErrorState,
    EmptyState,
    OfflineBanner,
    SourceSheet,
  ],
  template: `
    <app-barre [title]="m().netBarTitle" [backHref]="backHref" [heading]="net() === null" />
    <ion-content>
      <app-bandeau-hors-ligne [loaded]="loaded()" [subject]="m().netOfflineSubject" />
      <div class="app-lecture app-pile">
        @if (query() === null) {
          <app-etat-vide [title]="m().netMissingPeriod" />
          <a class="pr-btn pr-btn--secondaire app-etat-net__action" [routerLink]="backHref">
            {{ m().backToRecap }}
          </a>
        } @else {
          @switch (state().status) {
            @case ('loading') {
              <app-squelette [shapes]="loadingShapes" [label]="m().netLoading" />
            }
            @case ('error') {
              @if (notFound()) {
                <app-etat-vide [title]="m().netNotFound" [alert]="true" />
                <a class="pr-btn pr-btn--secondaire app-etat-net__action" [routerLink]="backHref">
                  {{ m().backToRecap }}
                </a>
              } @else {
                <app-etat-erreur [title]="m().netErrorTitle" (retry)="retry()" />
              }
            }
            @default {
              @if (net(); as state) {
                <app-etat-net
                  [state]="state"
                  [headingLevel]="1"
                  (archivedSourceRequested)="archivedSource.set({ source: $event })"
                />
                @if (elementLink(); as link) {
                  <a
                    class="pr-btn pr-btn--discret app-etat-net__action"
                    [routerLink]="link.commands"
                    [queryParams]="link.queryParams"
                    >{{ m().seeElement }}</a
                  >
                }
              }
            }
          }
        }
      </div>
    </ion-content>
    <app-feuille-source [content]="archivedSource()" (closed)="archivedSource.set(null)" />
  `,
  styles: `
    .app-etat-net__action {
      justify-self: start;
    }
  `,
})
export class EtatNetPage {
  protected readonly m = injectMessages(RECAP_I18N);
  private readonly elements = inject(ElementsService);
  private readonly links = inject(AppLinks);
  protected readonly backHref = this.links.currentTabUrl();
  protected readonly loadingShapes = LOADING_SHAPES;

  // Paramètres de route non requis : ion-router-outlet les lie juste après la création de la page.
  readonly kind = input<string | null | undefined>(undefined);
  readonly slug = input<string | null | undefined>(undefined);
  /** Début de l'intervalle, `YYYY-MM-DD` (paramètre `debut`). */
  readonly debut = input<string | null | undefined>(undefined);
  /** À la place de `debut` : version live de début. */
  readonly debutVersion = input<string | null | undefined>(undefined);
  /** Fin de l'intervalle (paramètre `fin`, absent = aujourd'hui). */
  readonly fin = input<string | null | undefined>(undefined);
  /** Étapes PTB (paramètre `ptb`, `1`). */
  readonly ptb = input<string | null | undefined>(undefined);

  protected readonly query = computed(
    () =>
      netQuery({
        kind: this.kind(),
        slug: this.slug(),
        debut: this.debut(),
        debutVersion: this.debutVersion(),
        fin: this.fin(),
        ptb: this.ptb(),
      }),
    { equal: sameNetQuery },
  );

  private readonly resource = rxResource({
    params: () => this.query() ?? undefined,
    stream: ({ params }) => this.elements.net(params.kind, params.slug, params.interval),
  });
  protected readonly state = resourceLoadState(this.resource);
  protected readonly loaded = computed(() => loadedOf(this.state()));
  protected readonly net = computed(() => this.loaded()?.data ?? null);
  protected readonly notFound = computed(() => {
    const state = this.state();
    return state.status === 'error' && state.error.is('not-found');
  });
  protected readonly elementLink = computed(() => {
    const net = this.net();
    if (net === null) {
      return null;
    }
    const to = this.query()?.interval.to;
    return this.links.element(
      net.element,
      to === undefined ? { from: net.interval.from } : { from: net.interval.from, to },
    );
  });

  protected readonly archivedSource = signal<ArchivedSource | null>(null);

  protected retry(): void {
    this.resource.reload();
  }
}
