import { render, TEST_API_URL } from '../../../../testing/test-providers';
import { ElementIcon } from './icone-element';
import { initialsOf } from './initials';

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

  it('remplace une image en échec par l’emplacement vide, sans la retenter', async () => {
    const fixture = await render(ElementIcon, { kind: 'perk', name: 'Sprint Burst', image });

    fixture.nativeElement.querySelector('img').dispatchEvent(new Event('error'));
    await fixture.whenStable();

    const placeholder = fixture.nativeElement.querySelector('span') as HTMLElement;
    expect(fixture.nativeElement.querySelector('img')).toBeNull();
    expect([...placeholder.classList].sort()).toEqual(['pr-vide', 'pr-vide--competence']);
    expect(placeholder.textContent?.trim()).toBe('SB');
    expect(placeholder.getAttribute('aria-hidden')).toBe('true');
  });

  it('nomme l’emplacement vide quand l’icône porte seule le nom', async () => {
    const fixture = await render(ElementIcon, {
      kind: 'killer',
      name: 'The Trapper',
      decorative: false,
      size: 'small',
    });
    const placeholder = fixture.nativeElement.querySelector('span') as HTMLElement;

    expect(placeholder.getAttribute('role')).toBe('img');
    expect(placeholder.getAttribute('aria-label')).toBe('The Trapper');
    expect([...placeholder.classList].sort()).toEqual([
      'pr-vide',
      'pr-vide--personnage',
      'pr-vide--petite',
    ]);
  });

  it('taille puce : 24 px, image ou emplacement vide', async () => {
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
  });
});

describe('initialsOf', () => {
  it.each([
    ['The Trapper', 'TR'],
    ['Bear Trap', 'BT'],
    ['Hex: No One Escapes Death', 'HN'],
    ['Élodie Rakoto', 'ÉR'],
    ['', ''],
  ])('%s → %s', (name, expected) => {
    expect(initialsOf(name)).toBe(expected);
  });
});
