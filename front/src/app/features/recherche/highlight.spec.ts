import { highlightQuery, splitHighlights, type TextSegment } from './highlight';

const rendered = (segments: TextSegment[]) =>
  segments.map((segment) => (segment.mark ? `[${segment.text}]` : segment.text)).join('');

describe('splitHighlights', () => {
  it('découpe selon des plages [début, longueur]', () => {
    const segments = splitHighlights('Bear Trap: Reduced the time', [[5, 4]]);

    expect(rendered(segments)).toBe('Bear [Trap]: Reduced the time');
    expect(segments.map((segment) => segment.text).join('')).toBe('Bear Trap: Reduced the time');
  });

  it('trie, fusionne les plages qui se chevauchent ou se touchent et rogne le reste', () => {
    expect(
      rendered(
        splitHighlights('abcdefghij', [
          [6, 2],
          [0, 2],
          [1, 2],
          [3, 1],
          [8, 50],
          [-4, 2],
          [5, 0],
        ]),
      ),
    ).toBe('[abcd]ef[ghij]');
  });

  it('rend le texte entier sans plage, et une chaîne vide sans planter', () => {
    expect(splitHighlights('Sprint Burst', [])).toEqual([{ text: 'Sprint Burst', mark: false }]);
    expect(splitHighlights('', [[0, 3]])).toEqual([{ text: '', mark: false }]);
  });
});

describe('highlightQuery', () => {
  it('surligne toutes les occurrences, casse ignorée', () => {
    expect(rendered(highlightQuery('The Trapper traps', 'trap'))).toBe('The [Trap]per [trap]s');
  });

  it('ignore les accents dans les deux sens et garde le texte d’origine', () => {
    expect(rendered(highlightQuery('Déjà Vu', 'deja'))).toBe('[Déjà] Vu');
    expect(rendered(highlightQuery('Deja Vu', 'déjà vu'))).toBe('[Deja Vu]');
  });

  it('ne surligne rien sans correspondance exacte ni saisie', () => {
    expect(rendered(highlightQuery('The Trapper', 'trpa'))).toBe('The Trapper');
    expect(rendered(highlightQuery('The Trapper', '  '))).toBe('The Trapper');
  });
});
