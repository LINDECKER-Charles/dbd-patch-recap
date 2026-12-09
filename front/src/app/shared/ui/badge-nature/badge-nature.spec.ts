import { render, textOf } from '../../../../testing/test-providers';
import { NatureBadge } from './badge-nature';

describe('NatureBadge', () => {
  it('associe glyphe muet, mot et classe de nature', async () => {
    const fixture = await render(NatureBadge, { nature: 'removal' });
    const badge = fixture.nativeElement.querySelector('span') as HTMLElement;

    expect(badge.className).toBe('pr-nature pr-nature--retrait');
    expect(textOf(badge)).toBe('Retrait');
    expect(badge.querySelector('svg')?.getAttribute('aria-hidden')).toBe('true');
  });

  it('traduit le mot', async () => {
    const fixture = await render(NatureBadge, { nature: 'comfort' }, 'en');

    expect(textOf(fixture.nativeElement)).toBe('Quality of life');
  });
});
