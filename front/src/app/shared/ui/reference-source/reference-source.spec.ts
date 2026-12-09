import { sourceRef } from '../../../../testing/fixtures';
import { render, textOf } from '../../../../testing/test-providers';
import { DOT, NBSP } from '../../../core/format/format';
import { SourceReference } from './reference-source';
import { sourcePathLabel } from './source-label';

describe('SourceReference', () => {
  it('ouvre la note d’origine dans un nouvel onglet, annoncé', async () => {
    const fixture = await render(SourceReference, {
      source: sourceRef(),
      elementName: 'Sprint Burst',
    });
    const link = fixture.nativeElement.querySelector('a.pr-source') as HTMLAnchorElement;

    expect(link.href).toBe('https://store.steampowered.com/news/app/381210/view/5123456789');
    expect(link.target).toBe('_blank');
    expect(link.rel).toBe('noopener noreferrer');
    expect(textOf(link)).toBe(`10.3.0${DOT}Survivor Perks (s'ouvre dans le navigateur)`);
  });

  it('propose la copie archivée quand la note n’est plus en ligne', async () => {
    const source = sourceRef({ online: false });
    const fixture = await render(SourceReference, { source });
    const requested: unknown[] = [];
    fixture.componentInstance.archivedRequested.subscribe((value) => requested.push(value));
    const button = fixture.nativeElement.querySelector('button.pr-source') as HTMLButtonElement;

    button.click();

    expect(button.getAttribute('aria-haspopup')).toBe('dialog');
    expect(textOf(button)).toContain(`Copie archivée le 18${NBSP}nov.${NBSP}2026`);
    expect(requested).toEqual([source]);
  });

  it('rend le bloc complet avec citation et méta', async () => {
    const fixture = await render(SourceReference, {
      source: sourceRef(),
      variant: 'block',
      quote: 'Become Exhausted for 60 seconds.',
    });
    const root = fixture.nativeElement as HTMLElement;

    expect(textOf(root.querySelector('.pr-ref__chemin .pr-version'))).toBe('10.3.0');
    expect(textOf(root.querySelector('.pr-ref__chemin [lang="en"]'))).toBe(
      'Survivor Perks › Sprint Burst',
    );
    expect(root.querySelector('blockquote')?.getAttribute('lang')).toBe('en');
    expect(textOf(root.querySelector('.pr-ref__meta'))).toContain('18');
  });
});

describe('sourcePathLabel', () => {
  it('ne répète pas le nom de l’élément', () => {
    expect(sourcePathLabel(sourceRef(), 'sprint burst')).toBe('Survivor Perks');
    expect(sourcePathLabel(sourceRef({ sectionPath: ['Sprint Burst'] }), 'Sprint Burst')).toBe(
      'Sprint Burst',
    );
  });
});
