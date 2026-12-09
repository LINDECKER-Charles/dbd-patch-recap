import type { Routes } from '@angular/router';
import type { PageTitleKey } from './core/navigation/page-title-strategy';

const title = (key: PageTitleKey): string => key;

/**
 * Pages de détail, déclarées une fois et répétées sous chaque onglet : le retour et l'onglet actif
 * restent cohérents quelle que soit l'origine de la navigation. Liens : `AppLinks`.
 */
const DETAIL_ROUTES: Routes = [
  {
    path: 'patch/:patchId',
    title: title('patch'),
    loadComponent: () => import('./features/patch/patch.page').then((m) => m.PatchPage),
  },
  {
    path: 'element/:kind/:slug',
    title: title('element'),
    loadComponent: () => import('./features/element/element.page').then((m) => m.ElementPage),
  },
  {
    path: 'etat-net/:kind/:slug',
    title: title('etatNet'),
    loadComponent: () =>
      import('./features/recap/etat-net/etat-net.page').then((m) => m.EtatNetPage),
  },
];

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'tabs/recap' },
  {
    path: 'tabs',
    loadComponent: () => import('./shell/tabs.page').then((m) => m.TabsPage),
    children: [
      {
        path: 'recap',
        children: [
          {
            path: '',
            title: title('recap'),
            loadComponent: () => import('./features/recap/recap.page').then((m) => m.RecapPage),
          },
          ...DETAIL_ROUTES,
        ],
      },
      {
        path: 'chronologie',
        children: [
          {
            path: '',
            title: title('chronologie'),
            loadComponent: () =>
              import('./features/chronologie/chronologie.page').then((m) => m.ChronologiePage),
          },
          ...DETAIL_ROUTES,
        ],
      },
      {
        path: 'recherche',
        children: [
          {
            path: '',
            title: title('recherche'),
            loadComponent: () =>
              import('./features/recherche/recherche.page').then((m) => m.RecherchePage),
          },
          ...DETAIL_ROUTES,
        ],
      },
      { path: '', pathMatch: 'full', redirectTo: 'recap' },
    ],
  },
  {
    path: 'reglages',
    title: title('reglages'),
    loadComponent: () => import('./features/reglages/reglages.page').then((m) => m.ReglagesPage),
  },
  { path: '**', redirectTo: 'tabs/recap' },
];
