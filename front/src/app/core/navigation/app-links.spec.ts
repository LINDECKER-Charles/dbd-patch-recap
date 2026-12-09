import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { provideTestEnvironment } from '../../../testing/test-providers';
import { AppLinks } from './app-links';

@Component({ template: '' })
class Blank {}

describe('AppLinks', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [...provideTestEnvironment(), provideRouter([{ path: '**', component: Blank }])],
    });
  });

  it('garde les pages de détail dans l’onglet courant', async () => {
    const links = TestBed.inject(AppLinks);
    await TestBed.inject(Router).navigateByUrl('/tabs/recherche');

    expect(links.patch('10.3.0', '5123-12')).toEqual({
      commands: ['/tabs', 'recherche', 'patch', '10.3.0'],
      queryParams: { changement: '5123-12' },
    });
    expect(links.element({ kind: 'perk', slug: 'sprint-burst' }).commands).toEqual([
      '/tabs',
      'recherche',
      'element',
      'perk',
      'sprint-burst',
    ]);
  });

  it('retombe sur le récap hors des onglets et porte l’intervalle', async () => {
    const links = TestBed.inject(AppLinks);
    await TestBed.inject(Router).navigateByUrl('/reglages');

    expect(
      links.netState(
        { kind: 'killer', slug: 'the-trapper' },
        { from: '2026-09-15', to: '2026-12-01' },
      ),
    ).toEqual({
      commands: ['/tabs', 'recap', 'etat-net', 'killer', 'the-trapper'],
      queryParams: { debut: '2026-09-15', fin: '2026-12-01' },
    });
  });

  it('ouvre le récap filtré sur un élément, avec son rôle', async () => {
    const links = TestBed.inject(AppLinks);
    await TestBed.inject(Router).navigateByUrl('/tabs/recherche');

    expect(links.recapOf({ key: 'killer:the-trapper', role: 'killer' })).toEqual({
      commands: ['/tabs', 'recap'],
      queryParams: { elements: 'killer:the-trapper', role: 'tueur' },
    });
    expect(links.recapOf({ key: 'map:coal-tower', role: null }).queryParams).toEqual({
      elements: 'map:coal-tower',
      role: 'tous',
    });
  });

  it('l’état net garde les étapes PTB du récap', () => {
    const links = TestBed.inject(AppLinks);
    expect(
      links.netState(
        { kind: 'perk', slug: 'sprint-burst' },
        { from: '2026-06-01', includePtb: true },
      ).queryParams,
    ).toEqual({ debut: '2026-06-01', ptb: '1' });
    expect(
      links.element(
        { kind: 'perk', slug: 'sprint-burst' },
        { from: '2026-06-01', includePtb: true },
      ).queryParams,
    ).toEqual({ debut: '2026-06-01' });
  });
});
