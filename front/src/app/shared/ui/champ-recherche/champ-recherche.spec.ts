import { render } from '../../../../testing/test-providers';
import { SEARCH_DEBOUNCE_MS, SearchField } from './champ-recherche';

describe('SearchField', () => {
  afterEach(() => vi.useRealTimers());

  async function setup() {
    const fixture = await render(SearchField);
    const terms: string[] = [];
    fixture.componentInstance.termChange.subscribe((term) => terms.push(term));
    const root = fixture.nativeElement as HTMLElement;
    const input = root.querySelector('input') as HTMLInputElement;
    const type = (value: string) => {
      input.value = value;
      input.dispatchEvent(new Event('input'));
    };
    return { fixture, root, input, terms, type };
  }

  it('étiquette le champ et le relie à son aide', async () => {
    const { root, input } = await setup();

    expect(root.querySelector('form')?.getAttribute('role')).toBe('search');
    expect(root.querySelector(`label[for="${input.id}"]`)).not.toBeNull();
    expect(
      root.querySelector(`#${input.getAttribute('aria-describedby')}`)?.textContent,
    ).toBeTruthy();
  });

  it('attend la fin de la frappe avant de chercher', async () => {
    vi.useFakeTimers();
    const { terms, type } = await setup();

    type('spr');
    type('sprint ');
    vi.advanceTimersByTime(SEARCH_DEBOUNCE_MS - 1);
    expect(terms).toEqual([]);

    vi.advanceTimersByTime(1);
    expect(terms).toEqual(['sprint']);
  });

  it('cherche tout de suite sur Entrée', async () => {
    vi.useFakeTimers();
    const { root, terms, type } = await setup();

    type('hex');
    root.querySelector('form')?.dispatchEvent(new Event('submit', { cancelable: true }));
    vi.advanceTimersByTime(SEARCH_DEBOUNCE_MS);

    expect(terms).toEqual(['hex']);
  });

  it('efface la saisie et rend le focus au champ', async () => {
    const { fixture, root, input, terms, type } = await setup();
    type('hex');
    await fixture.whenStable();

    (root.querySelector('.app-champ__effacer') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(fixture.componentInstance.value()).toBe('');
    expect(terms.at(-1)).toBe('');
    expect(document.activeElement).toBe(input);
  });
});
