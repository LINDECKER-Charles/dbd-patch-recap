import type { ElementKind } from '../../../core/api/contract';
import { render, TEST_API_URL } from '../../../../testing/test-providers';
import { PICTO_PATHS } from '../picto/pictos';
import { ElementIcon } from './icone-element';

/** Tracé du pictogramme rendu, null s'il n'y en a pas. */
function pictoPath(host: HTMLElement): string | null {
  return host.querySelector('svg.pr-picto path')?.getAttribute('d') ?? null;
}

describe('ElementIcon', () => {
  const image = { url: '/media/perks/sprint-burst.png', width: 256, height: 256 };

  it('préfixe l’image par l’origine de l’API et la tait quand le nom est écrit', async () => {
    const fixture = await render(ElementIcon, {
      kind: 'perk',
      name: 'Sprint Burst',
      image,
      size: 'card',
    });
    const img = fixture.nativeElement.querySelector('img') as HTMLImageElement;

    expect(img.getAttribute('src')).toBe(`${TEST_API_URL}/media/perks/sprint-burst.png`);
    expect(img.alt).toBe('');
    expect([...img.classList].sort()).toEqual(['pr-change__icone', 'pr-icone']);
    expect(img.getAttribute('width')).toBe('56');
  });

  it('remplace une image en échec par le pictogramme de la famille, sans la retenter', async () => {
    const fixture = await render(ElementIcon, { kind: 'perk', name: 'Sprint Burst', image });

    fixture.nativeElement.querySelector('img').dispatchEvent(new Event('error'));
    await fixture.whenStable();

    const frame = fixture.nativeElement.querySelector('span') as HTMLElement;
    expect(fixture.nativeElement.querySelector('img')).toBeNull();
    expect([...frame.classList].sort()).toEqual(['pr-vide', 'pr-vide--competence']);
    expect(pictoPath(frame)).toBe(PICTO_PATHS.competence);
    expect(frame.textContent?.trim()).toBe('');
    expect(frame.getAttribute('aria-hidden')).toBe('true');
  });

  it.each<[ElementKind, string]>([
    ['killer', PICTO_PATHS.tueur],
    ['survivor', PICTO_PATHS.survivant],
    ['power', PICTO_PATHS.pouvoir],
    ['addon', PICTO_PATHS.addon],
    ['item', PICTO_PATHS.objet],
    ['offering', PICTO_PATHS.offrande],
    ['map', PICTO_PATHS.map],
    ['realm', PICTO_PATHS.royaume],
    ['chapter', PICTO_PATHS.chapitre],
    ['mode', PICTO_PATHS.mode],
    ['system', PICTO_PATHS.systeme],
  ])('sans image, un élément %s montre le pictogramme de sa famille', async (kind, path) => {
    const fixture = await render(ElementIcon, { kind, name: 'Anything' });

    expect(fixture.nativeElement.querySelector('img')).toBeNull();
    expect(pictoPath(fixture.nativeElement)).toBe(path);
  });

  it('nomme l’icône quand elle porte seule le nom', async () => {
    const fixture = await render(ElementIcon, {
      kind: 'killer',
      name: 'The Trapper',
      decorative: false,
      size: 'small',
    });
    const frame = fixture.nativeElement.querySelector('span') as HTMLElement;

    expect(frame.getAttribute('role')).toBe('img');
    expect(frame.getAttribute('aria-label')).toBe('The Trapper');
    expect(frame.getAttribute('lang')).toBe('en');
    expect(frame.hasAttribute('aria-hidden')).toBe(false);
    expect([...frame.classList].sort()).toEqual([
      'pr-vide',
      'pr-vide--personnage',
      'pr-vide--petite',
    ]);
  });

  it('montre l’image prêtée d’un add-on dans la forme de sa famille', async () => {
    const fixture = await render(ElementIcon, {
      kind: 'addon',
      name: 'Iridescent Stone',
      image: { url: '/media/05-pouvoirs/bear-trap.png', width: null, height: null },
      size: 'small',
      selected: true,
    });
    const frame = fixture.nativeElement.querySelector('span') as HTMLElement;
    const img = frame.querySelector('img') as HTMLImageElement;

    expect([...frame.classList].sort()).toEqual([
      'pr-icone--choisie',
      'pr-vide',
      'pr-vide--addon',
      'pr-vide--petite',
    ]);
    expect(img.getAttribute('src')).toBe(`${TEST_API_URL}/media/05-pouvoirs/bear-trap.png`);
    expect(img.className).toBe('pr-vide__image');
    expect(img.alt).toBe('');

    img.dispatchEvent(new Event('error'));
    await fixture.whenStable();
    expect(fixture.nativeElement.querySelector('img')).toBeNull();
    expect(pictoPath(fixture.nativeElement)).toBe(PICTO_PATHS.addon);
  });

  it('recadre la vue d’une map comme un portrait', async () => {
    const fixture = await render(ElementIcon, {
      kind: 'map',
      name: 'Mount Ormond Resort',
      image: { url: '/media/06-maps/ormond/vue-01.jpg', width: null, height: null },
    });
    const img = fixture.nativeElement.querySelector('img') as HTMLImageElement;

    expect([...img.classList].sort()).toEqual(['pr-icone', 'pr-icone--vue']);
  });

  it('taille puce : 24 px, image ou pictogramme', async () => {
    const fixture = await render(ElementIcon, {
      kind: 'survivor',
      name: 'Meg Thomas',
      image,
      size: 'chip',
    });
    const img = fixture.nativeElement.querySelector('img') as HTMLImageElement;

    expect([...img.classList].sort()).toEqual([
      'app-icone--puce',
      'pr-icone',
      'pr-icone--portrait',
    ]);
    expect(img.getAttribute('width')).toBe('24');

    img.dispatchEvent(new Event('error'));
    await fixture.whenStable();
    expect([...fixture.nativeElement.querySelector('span').classList].sort()).toEqual([
      'app-icone--puce',
      'pr-vide',
      'pr-vide--personnage',
    ]);
    expect(pictoPath(fixture.nativeElement)).toBe(PICTO_PATHS.survivant);
  });
});
