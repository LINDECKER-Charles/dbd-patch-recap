import { changeLine } from '../../../../testing/fixtures';
import { quoteOf } from './feuille-source';

describe('quoteOf', () => {
  it('cite les lignes du bloc dans l’ordre, une par ligne', () => {
    expect(
      quoteOf([
        changeLine({ text: 'Sprint Burst:' }),
        changeLine({ text: 'Increased the Exhausted duration to 60 seconds.' }),
      ]),
    ).toBe('Sprint Burst:\nIncreased the Exhausted duration to 60 seconds.');
  });

  it('ne cite rien pour un bloc vide', () => {
    expect(quoteOf([])).toBeNull();
    expect(quoteOf([changeLine({ text: '  ' })])).toBeNull();
  });
});
