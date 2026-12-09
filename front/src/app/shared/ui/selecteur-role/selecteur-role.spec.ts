import { render } from '../../../../testing/test-providers';
import { PICTO_PATHS } from '../picto/pictos';
import { RoleSelector } from './selecteur-role';

describe('RoleSelector', () => {
  function radios(root: HTMLElement): HTMLButtonElement[] {
    return [...root.querySelectorAll<HTMLButtonElement>('[role="radio"]')];
  }

  it('propose Tueurs, Survivants, Les deux dans un radiogroup nommé', async () => {
    const fixture = await render(RoleSelector);
    const root = fixture.nativeElement as HTMLElement;

    expect(root.querySelector('[role="radiogroup"]')?.getAttribute('aria-label')).toBeTruthy();
    expect(radios(root).map((radio) => radio.textContent?.trim())).toEqual([
      'Tueurs',
      'Survivants',
      'Les deux',
    ]);
    expect(radios(root).map((radio) => radio.getAttribute('aria-checked'))).toEqual([
      'false',
      'false',
      'true',
    ]);
    expect(
      radios(root).map((radio) => radio.querySelector('.pr-picto path')?.getAttribute('d')),
    ).toEqual([PICTO_PATHS.tueur, PICTO_PATHS.survivant, PICTO_PATHS['les-deux']]);
  });

  it('ne met que le segment coché dans l’ordre de tabulation', async () => {
    const fixture = await render(RoleSelector, { value: 'survivor' });

    expect(radios(fixture.nativeElement).map((radio) => radio.tabIndex)).toEqual([-1, 0, -1]);
  });

  it('déplace et sélectionne au clavier, en boucle', async () => {
    const fixture = await render(RoleSelector, { value: 'killer' });
    const [killer] = radios(fixture.nativeElement);

    killer.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowLeft', bubbles: true }));
    await fixture.whenStable();

    expect(fixture.componentInstance.value()).toBe('both');
    expect(document.activeElement).toBe(radios(fixture.nativeElement)[2]);

    radios(fixture.nativeElement)[2].dispatchEvent(new KeyboardEvent('keydown', { key: 'Home' }));
    await fixture.whenStable();
    expect(fixture.componentInstance.value()).toBe('killer');
  });

  it('sert de segment générique', async () => {
    const fixture = await render(RoleSelector, {
      value: 'en',
      label: 'Langue',
      options: [
        { value: 'fr', label: 'Français', tone: 'tous' },
        { value: 'en', label: 'English', tone: 'tous', lang: 'en' },
      ],
    });
    const [, english] = radios(fixture.nativeElement);

    expect(english.getAttribute('lang')).toBe('en');
    expect(english.getAttribute('aria-checked')).toBe('true');
    expect(english.className).toBe('pr-role__opt pr-role__opt--tous');
  });
});
