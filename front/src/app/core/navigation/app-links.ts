import { inject, Injectable } from '@angular/core';
import { type Params, Router } from '@angular/router';
import type { ElementKind, ElementRef } from '../api/contract';
import type { RoleFilter } from '../preferences/preferences';

export type TabId = 'recap' | 'chronologie' | 'recherche';
export const TABS: readonly TabId[] = ['recap', 'chronologie', 'recherche'];

/** Lien prêt pour `[routerLink]` + `[queryParams]`. */
export interface AppLink {
  readonly commands: readonly string[];
  readonly queryParams?: Params;
}

/** Paramètres de requête d'intervalle partagés par le récap, la fiche et l'état net (§1.2). */
export const IntervalParams = {
  from: 'debut',
  fromVersion: 'debutVersion',
  to: 'fin',
} as const;

/** Paramètre « PTB affichées » partagé par le récap et l'état net (`1` / `0`). */
export const PTB_PARAM = 'ptb';

/** Paramètre du rôle du récap, valeur en français (ROLE_SLUG). */
export const ROLE_PARAM = 'role';

export const ROLE_SLUG: Readonly<Record<RoleFilter, string>> = {
  killer: 'tueur',
  survivor: 'survivant',
  both: 'tous',
};

/** Paramètre des éléments choisis du récap : clés `kind:slug` séparées par des virgules. */
export const ELEMENTS_PARAM = 'elements';

/** Intervalle porté par un lien : bornes du récap et, pour l'état net, ses étapes PTB. */
export interface LinkInterval {
  readonly from: string;
  readonly to?: string;
  readonly includePtb?: boolean;
}

/**
 * Construit les liens de l'app. Les pages de détail sont déclarées sous chaque onglet : un lien
 * reste dans l'onglet courant pour que le retour et l'onglet actif restent cohérents.
 */
@Injectable({ providedIn: 'root' })
export class AppLinks {
  private readonly router = inject(Router);

  currentTab(): TabId {
    const segment = /^\/tabs\/([^/?#;]+)/.exec(this.router.url)?.[1];
    return TABS.includes(segment as TabId) ? (segment as TabId) : 'recap';
  }

  /** Racine de l'onglet courant : retour par défaut d'une page de détail ouverte directement. */
  currentTabUrl(): string {
    return `/tabs/${this.currentTab()}`;
  }

  tab(tab: TabId, queryParams?: Params): AppLink {
    return { commands: ['/tabs', tab], queryParams };
  }

  patch(patchId: string, changeId?: string): AppLink {
    return {
      commands: ['/tabs', this.currentTab(), 'patch', patchId],
      queryParams: changeId === undefined ? undefined : { changement: changeId },
    };
  }

  element(ref: { kind: ElementKind; slug: string }, interval?: LinkInterval): AppLink {
    return {
      commands: ['/tabs', this.currentTab(), 'element', ref.kind, ref.slug],
      queryParams: interval === undefined ? undefined : intervalParams(interval),
    };
  }

  /** `includePtb` : l'état net garde les étapes PTB que montrait le récap. */
  netState(ref: { kind: ElementKind; slug: string }, interval: LinkInterval): AppLink {
    const params = intervalParams(interval);
    return {
      commands: ['/tabs', this.currentTab(), 'etat-net', ref.kind, ref.slug],
      queryParams: interval.includePtb ? { ...params, [PTB_PARAM]: '1' } : params,
    };
  }

  /**
   * Récap depuis la dernière partie filtré sur un élément. Le rôle de l'élément est imposé : une
   * préférence pour l'autre rôle viderait sinon le récap.
   */
  recapOf(element: Pick<ElementRef, 'key' | 'role'>): AppLink {
    return this.tab('recap', {
      [ELEMENTS_PARAM]: element.key,
      [ROLE_PARAM]: ROLE_SLUG[element.role ?? 'both'],
    });
  }

  settings(): AppLink {
    return { commands: ['/reglages'] };
  }
}

function intervalParams(interval: LinkInterval): Params {
  return interval.to === undefined
    ? { [IntervalParams.from]: interval.from }
    : { [IntervalParams.from]: interval.from, [IntervalParams.to]: interval.to };
}
