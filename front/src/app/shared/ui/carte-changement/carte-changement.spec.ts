import { changeBlock, changeLine, elementRef, itemOwnedAddon } from '../../../../testing/fixtures';
import { render, textOf } from '../../../../testing/test-providers';
import { DOT } from '../../../core/format/format';
import { PICTO_PATHS } from '../picto/pictos';
import { ChangeCard } from './carte-changement';

describe('ChangeCard', () => {
  it('présente l’élément, ses natures, le texte d’origine et la source', async () => {
    const fixture = await render(ChangeCard, { block: changeBlock(), patchType: 'hotfix' });
    const root = fixture.nativeElement as HTMLElement;

    expect(root.querySelector('article.pr-change')).not.toBeNull();
    expect(textOf(root.querySelector('.pr-change__type'))).toBe(`Compétence${DOT}Meg Thomas`);
    expect(textOf(root.querySelector('h3.pr-change__nom span[lang="en"]'))).toBe('Sprint Burst');
    expect(textOf(root.querySelector('h3.pr-change__nom .app-nom-fr'))).toBe('Sprint');
    expect(textOf(root.querySelector('.pr-nature'))).toBe('Nerf');
    expect(textOf(root.querySelector('.pr-patch'))).toBe('Hotfix');
    expect(root.querySelector('.pr-change__texte')?.getAttribute('lang')).toBe('en');
    expect(textOf(root.querySelector('.app-note'))).toBe(
      'Increased the Exhausted duration to 60 seconds (was 50 seconds).',
    );
    expect(root.querySelector('a.pr-source')?.getAttribute('rel')).toBe('noopener noreferrer');
  });

  it('nomme un objet de survivant propriétaire d’un add-on', async () => {
    const { item, addon } = itemOwnedAddon();
    const fixture = await render(ChangeCard, {
      block: changeBlock({ elementPath: [item, addon], category: 'addons' }),
    });
    const root = fixture.nativeElement as HTMLElement;

    expect(textOf(root.querySelector('.pr-change__type'))).toBe(`Add-on${DOT}Fog Vial`);
    expect(textOf(root.querySelector('h3.pr-change__nom span[lang="en"]'))).toBe('Murky Reagent');
  });

  it('étiquette les notes de développeur et grise le contexte', async () => {
    const block = changeBlock({
      lines: [
        changeLine({ text: 'Exhausted:', status: 'context' }),
        changeLine({ text: 'We felt it was too strong.', devNote: true, depth: 1 }),
      ],
    });
    const fixture = await render(ChangeCard, { block });
    const notes = [...fixture.nativeElement.querySelectorAll('.app-note')] as HTMLElement[];

    expect(notes[0].classList).toContain('app-note--contexte');
    expect(notes[1].classList).toContain('app-note--dev');
    expect(notes[1].style.getPropertyValue('--app-profondeur')).toBe('1');
    expect(textOf(fixture.nativeElement.querySelector('.app-note__etiquette'))).toBe(
      'Note des développeurs',
    );
  });

  it('marque un retrait et un bloc sans élément', async () => {
    const block = changeBlock({ natures: ['removal'], elementPath: [], category: 'ui' });
    const fixture = await render(ChangeCard, { block });
    const root = fixture.nativeElement as HTMLElement;

    expect(root.querySelector('.pr-change--retrait')).not.toBeNull();
    expect(root.querySelector('.pr-vide--generique')?.getAttribute('aria-hidden')).toBe('true');
    // Sans élément, l'icône est le pictogramme de la catégorie du bloc.
    expect(root.querySelector('.pr-vide--generique .pr-picto path')?.getAttribute('d')).toBe(
      PICTO_PATHS.interface,
    );
    expect(textOf(root.querySelector('.pr-change__nom'))).toBe('Sprint Burst');
  });

  it('renvoie vers l’historique à partir de deux étapes', async () => {
    const fixture = await render(ChangeCard, {
      block: changeBlock(),
      element: elementRef(),
      stepCount: 3,
      stepsLink: { commands: ['/tabs/recap/etat-net', 'perk', 'sprint-burst'] },
    });
    const steps = fixture.nativeElement.querySelector('a.pr-change__etapes') as HTMLAnchorElement;

    expect(textOf(steps)).toBe('3 modifications sur la période');
    expect(steps.getAttribute('href')).toBe('/tabs/recap/etat-net/perk/sprint-burst');
  });
});
