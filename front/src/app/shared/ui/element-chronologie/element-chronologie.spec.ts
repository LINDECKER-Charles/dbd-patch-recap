import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import type { PatchSummary } from '../../../core/api/contract';
import { DOT } from '../../../core/format/format';
import { patchSummary } from '../../../../testing/fixtures';
import { provideTestEnvironment, textOf, useLanguage } from '../../../../testing/test-providers';
import { TimelineItem } from './element-chronologie';

@Component({
  imports: [TimelineItem],
  template: `<ol class="pr-chrono">
    <li app-element-chronologie [patch]="patch()"></li>
  </ol>`,
})
class Host {
  readonly patch = signal<PatchSummary>(patchSummary());
}

describe('TimelineItem', () => {
  async function setup(patch: PatchSummary) {
    TestBed.configureTestingModule({ providers: provideTestEnvironment() });
    useLanguage('fr');
    const fixture = TestBed.createComponent(Host);
    fixture.componentInstance.patch.set(patch);
    await fixture.whenStable();
    const item = fixture.nativeElement.querySelector('li') as HTMLLIElement;
    return Object.assign(item, { stable: () => fixture.whenStable() });
  }

  it('reste un li direct de la liste, avec un lien vers le détail', async () => {
    const item = await setup(patchSummary());

    expect(item.parentElement?.tagName).toBe('OL');
    expect(item.className).toContain('pr-chrono__item--chapitre');
    expect(item.querySelector('a')?.getAttribute('href')).toBe('/tabs/recap/patch/10.3.0');
    expect(item.querySelector('a')?.getAttribute('lang')).toBe('en');
  });

  it('résume un chapitre par ses nouveautés', async () => {
    const item = await setup(patchSummary());

    expect(textOf(item.querySelector('.pr-chrono__resume'))).toBe(
      `Nouveau tueur, nouveau survivant, 6 nouvelles compétences${DOT}48 changements${DOT}12 correctifs`,
    );
  });

  it('résume un correctif par ses catégories principales', async () => {
    const item = await setup(
      patchSummary({ type: 'hotfix', name: null, id: '10.3.1', version: '10.3.1', keyart: null }),
    );

    expect(textOf(item.querySelector('a'))).toBe('Correctifs');
    expect(item.querySelector('a')?.hasAttribute('lang')).toBe(false);
    expect(textOf(item.querySelector('.pr-chrono__resume'))).toBe(
      `48 changements${DOT}12 correctifs${DOT}compétences, tueurs, maps…`,
    );
  });

  it('résume un patch de seuls correctifs par leur nombre, jamais « 0 changement »', async () => {
    const item = await setup(
      patchSummary({
        type: 'bugfix',
        name: null,
        id: '6.7.1',
        version: '6.7.1',
        keyart: null,
        changeCount: 0,
        bugfixCount: 82,
        categories: [],
      }),
    );

    expect(textOf(item.querySelector('.pr-chrono__resume'))).toBe('82 correctifs');
  });

  it('omet une key art en échec', async () => {
    const item = await setup(
      patchSummary({
        keyart: { url: '/media/keyart/10.3.0.jpg', width: 1600, height: 900, framed: false },
      }),
    );
    const image = item.querySelector('img') as HTMLImageElement;
    expect(image.alt).toBe('');

    image.dispatchEvent(new Event('error'));
    await item.stable();

    expect(item.querySelector('img')).toBeNull();
  });
});
