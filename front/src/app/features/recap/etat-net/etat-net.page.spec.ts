import { TestBed } from '@angular/core/testing';
import { provideIonicAngular } from '@ionic/angular';
import { type Observable, of, throwError } from 'rxjs';
import { netState } from '../../../../testing/fixtures';
import { provideTestEnvironment, textOf, useLanguage } from '../../../../testing/test-providers';
import { ApiError } from '../../../core/api/api-error';
import type { NetState } from '../../../core/api/contract';
import { ElementsService } from '../../../core/data/elements-service';
import type { RecapQuery } from '../../../core/data/interval-query';
import type { Loaded } from '../../../core/data/network-first';
import { EtatNetPage, netQuery } from './etat-net.page';

function loaded(data: NetState): Loaded<NetState> {
  return { data, origin: 'network', savedAt: '2026-12-01T18:00:00Z', offline: false, error: null };
}

async function renderPage(
  inputs: Record<string, string>,
  response: () => Observable<Loaded<NetState>> = () => of(loaded(netState())),
) {
  const calls: { kind: string; slug: string; interval: RecapQuery }[] = [];
  TestBed.configureTestingModule({
    providers: [
      ...provideTestEnvironment(),
      provideIonicAngular({ mode: 'md' }),
      {
        provide: ElementsService,
        useValue: {
          net: (kind: string, slug: string, interval: RecapQuery) => {
            calls.push({ kind, slug, interval });
            return response();
          },
        },
      },
    ],
  });
  useLanguage('fr');
  const fixture = TestBed.createComponent(EtatNetPage);
  for (const [name, value] of Object.entries(inputs)) {
    fixture.componentRef.setInput(name, value);
  }
  await fixture.whenStable();
  return { root: fixture.nativeElement as HTMLElement, calls };
}

describe('EtatNetPage', () => {
  it('valide l’élément et la période avant toute requête', () => {
    const params = {
      kind: 'perk',
      slug: 'sprint-burst',
      debut: null,
      debutVersion: null,
      fin: null,
      ptb: null,
    };
    expect(netQuery({ ...params, debut: '2026-09-15', fin: '2026-12-01' })).toEqual({
      kind: 'perk',
      slug: 'sprint-burst',
      interval: { from: '2026-09-15', to: '2026-12-01', includePtb: false },
    });
    expect(netQuery({ ...params, debutVersion: '10.2.0', fin: 'hier' })?.interval).toEqual({
      fromVersion: '10.2.0',
      to: undefined,
      includePtb: false,
    });
    expect(netQuery(params)).toBeNull();
    expect(netQuery({ ...params, kind: 'inconnu', debut: '2026-09-15' })).toBeNull();
  });

  it('transmet les PTB du lien du récap à l’état net', async () => {
    const { calls } = await renderPage({
      kind: 'item',
      slug: 'acid-bottle',
      debut: '2026-06-01',
      ptb: '1',
    });

    expect(calls[0].interval).toEqual({ from: '2026-06-01', to: undefined, includePtb: true });
  });

  it('montre avant, après et les étapes sous un seul h1', async () => {
    const { root, calls } = await renderPage({
      kind: 'perk',
      slug: 'sprint-burst',
      debut: '2026-09-15',
    });

    expect(calls).toEqual([
      {
        kind: 'perk',
        slug: 'sprint-burst',
        interval: { from: '2026-09-15', to: undefined, includePtb: false },
      },
    ]);
    expect([...root.querySelectorAll('h1')].map((h1) => textOf(h1))).toEqual(['Sprint Burst']);
    expect(root.querySelector('del')).not.toBeNull();
    expect(root.querySelectorAll('.pr-etapes > li')).toHaveLength(2);
    const link = [...root.querySelectorAll('a')].find(
      (anchor) => textOf(anchor) === "Voir la fiche de l'élément",
    );
    expect(link?.getAttribute('href')).toContain('/element/perk/sprint-burst?debut=2026-09-15');
  });

  it('sans période : le dit et ne charge rien', async () => {
    const { root, calls } = await renderPage({ kind: 'perk', slug: 'sprint-burst' });

    expect(calls).toEqual([]);
    expect(textOf(root.querySelector('.app-vide__titre'))).toBe("La période n'est pas indiquée.");
    expect([...root.querySelectorAll('h1')].map((h1) => textOf(h1))).toEqual(['État net']);
  });

  it('élément inconnu : introuvable', async () => {
    const { root } = await renderPage({ kind: 'perk', slug: 'absent', debut: '2026-09-15' }, () =>
      throwError(() => new ApiError({ status: 404, code: 'not-found', message: 'absent' })),
    );

    expect(textOf(root.querySelector('.app-vide__titre'))).toBe('Cet élément est introuvable.');
  });

  it('échec serveur : « Réessayer »', async () => {
    const { root } = await renderPage(
      { kind: 'perk', slug: 'sprint-burst', debut: '2026-09-15' },
      () => throwError(() => new ApiError({ status: 500, code: 'unexpected', message: 'ko' })),
    );

    expect(textOf(root.querySelector('.app-vide__titre'))).toBe(
      "L'état net n'a pas pu être chargé.",
    );
    expect(textOf(root.querySelector('.app-vide button'))).toBe('Réessayer');
  });
});
