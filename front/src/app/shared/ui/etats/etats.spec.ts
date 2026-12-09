import { TestBed } from '@angular/core/testing';
import { render, textOf } from '../../../../testing/test-providers';
import { ApiError } from '../../../core/api/api-error';
import type { Loaded } from '../../../core/data/network-first';
import { NBSP } from '../../../core/format/format';
import { OfflineBanner } from './bandeau-hors-ligne';
import { ErrorState } from './etat-erreur';
import { EmptyState } from './etat-vide';
import { Skeleton } from './squelette';

describe('États génériques', () => {
  it('squelette : formes muettes et statut lisible', async () => {
    const fixture = await render(Skeleton, {
      shapes: ['title', 'card'],
      label: 'Chargement du récap…',
    });
    const root = fixture.nativeElement as HTMLElement;

    expect(textOf(root.querySelector('[role="status"]'))).toBe('Chargement du récap…');
    expect(root.querySelector('[aria-busy="true"]')).not.toBeNull();
    expect([...root.querySelectorAll('.app-sq')].map((shape) => shape.className)).toEqual([
      'app-sq app-sq--titre',
      'app-sq app-sq--carte',
    ]);
    expect(root.querySelectorAll('.app-sq[aria-hidden="true"]')).toHaveLength(2);
  });

  it('vide : titre, aide et action facultative', async () => {
    const fixture = await render(EmptyState, {
      title: 'Aucun patch ne correspond à ces filtres.',
      actionLabel: 'Tout effacer',
    });
    const root = fixture.nativeElement as HTMLElement;
    let actions = 0;
    fixture.componentInstance.action.subscribe(() => actions++);

    expect(textOf(root.querySelector('.app-vide__titre'))).toBe(
      'Aucun patch ne correspond à ces filtres.',
    );
    (root.querySelector('button') as HTMLButtonElement).click();
    expect(actions).toBe(1);
  });

  it('erreur : alerte et « Réessayer » principal', async () => {
    const fixture = await render(ErrorState, { title: "Le récap n'a pas pu être chargé." });
    const root = fixture.nativeElement as HTMLElement;
    let retries = 0;
    fixture.componentInstance.retry.subscribe(() => retries++);
    const button = root.querySelector('button') as HTMLButtonElement;

    expect(root.querySelector('[role="alert"]')).not.toBeNull();
    expect(button.className).toBe('pr-btn pr-btn--principal');
    expect(textOf(button)).toBe('Réessayer');
    button.click();
    expect(retries).toBe(1);
  });

  it('hors ligne : bandeau de statut', async () => {
    const fixture = await render(OfflineBanner, {
      message: 'Hors ligne : récap enregistré le 1 déc.',
    });
    const banner = fixture.nativeElement.querySelector('.app-bandeau') as HTMLElement;

    expect(banner.getAttribute('role')).toBe('status');
    expect(textOf(banner)).toBe('Hors ligne : récap enregistré le 1 déc.');
    expect(banner.querySelector('svg')?.getAttribute('aria-hidden')).toBe('true');
  });

  it('hors ligne : se déduit de la donnée chargée, rien pour une donnée réseau', async () => {
    const savedAt = '2026-12-03T10:00:00Z';
    const unreachable = new ApiError({ status: 0, code: 'network-unavailable', message: 'x' });
    const failure = new ApiError({ status: 503, code: 'unexpected', message: 'x' });
    const cases: [Loaded<number>, string | null, boolean][] = [
      [{ data: 1, origin: 'network', savedAt, offline: false, error: null }, null, false],
      [
        { data: 1, origin: 'cache', savedAt, offline: true, error: unreachable },
        `Hors ligne${NBSP}: patch enregistré le 3${NBSP}déc.${NBSP}2026.`,
        true,
      ],
      [
        { data: 1, origin: 'cache', savedAt, offline: false, error: failure },
        `Données enregistrées le 3${NBSP}déc.${NBSP}2026.`,
        false,
      ],
    ];
    for (const [loaded, text, glyph] of cases) {
      TestBed.resetTestingModule();
      const fixture = await render(OfflineBanner, { loaded, subject: 'patch enregistré' });
      const banner = fixture.nativeElement.querySelector('.app-bandeau') as HTMLElement | null;

      expect(banner === null ? null : textOf(banner)).toBe(text);
      expect(banner?.querySelector('svg') != null).toBe(glyph);
    }
  });
});
