import { elementRef, itemOwnedAddon } from '../../../testing/fixtures';
import {
  facetRows,
  keepRole,
  keyKind,
  keyLabel,
  parseFacetKey,
  selectedElements,
  toggleElement,
  unknownKeys,
  viewRole,
} from './recap-facets';
import { filterRecap, keyRoles, NO_FILTERS } from './recap-view';
import {
  BEAR_TRAP,
  blockOf,
  COAL_TOWER,
  facetOf,
  itemOf,
  MEG_THOMAS,
  P1030,
  sampleRecap,
  SPRINT_BURST,
  stepOf,
  TRAPPER,
} from './testing/recap-fixtures';

const rowsOf = (role: 'killer' | 'survivor' | 'both') =>
  facetRows(sampleRecap(), role).map((row) => [
    row.kind,
    row.facets.map((facet) => facet.element.key),
  ]);

describe('Galerie de filtres du récap', () => {
  it('une rangée par type présent, dans l’ordre des facettes', () => {
    expect(rowsOf('both')).toEqual([
      ['killer', [TRAPPER.key]],
      ['survivor', [MEG_THOMAS.key]],
      ['power', [BEAR_TRAP.key]],
      ['perk', [SPRINT_BURST.key]],
      ['map', [COAL_TOWER.key]],
    ]);
  });

  it('le rôle actif restreint les rangées, les éléments neutres restent', () => {
    expect(rowsOf('killer')).toEqual([
      ['killer', [TRAPPER.key]],
      ['power', [BEAR_TRAP.key]],
      ['map', [COAL_TOWER.key]],
    ]);
    expect(rowsOf('survivor').map(([kind]) => kind)).toEqual(['survivor', 'perk', 'map']);
  });

  describe('comptes sous un rôle', () => {
    const HADDONFIELD = elementRef({
      key: 'map:lampkin-lane',
      kind: 'map',
      slug: 'lampkin-lane',
      name: 'Lampkin Lane',
      role: null,
      owner: null,
    });
    /**
     * Récap type, plus : un change de rôle survivant sans élément qui cite The Trapper ; des
     * correctifs qui lient Coal Tower puis Lampkin Lane (neutres) à The Trapper. Les facettes
     * comptent tous rôles confondus, comme l'API.
     */
    function roleRecap() {
      const base = sampleRecap();
      const [summary] = base.bugfixes;
      const mention = itemOf(
        null,
        'other',
        [stepOf(P1030, [blockOf('x-1', P1030, null, { category: 'other', mentions: [TRAPPER] })])],
        { role: 'survivor' },
      );
      return sampleRecap({
        items: [...base.items, mention],
        bugfixes: [
          {
            ...summary,
            count: 4,
            keys: [...summary.keys, [COAL_TOWER.key, TRAPPER.key], [HADDONFIELD.key, TRAPPER.key]],
            categories: [...summary.categories, 'maps', 'maps'],
          },
        ],
        facets: [
          facetOf(TRAPPER, 3, 3),
          facetOf(MEG_THOMAS, 2, 1),
          facetOf(BEAR_TRAP, 2),
          facetOf(SPRINT_BURST, 2, 1),
          facetOf(COAL_TOWER, 1, 1),
          facetOf(HADDONFIELD, 0, 1),
        ],
      });
    }
    const counts = (role: 'killer' | 'survivor' | 'both') =>
      Object.fromEntries(
        facetRows(roleRecap(), role).flatMap((row) =>
          row.facets.map((facet) => [facet.element.key, [facet.changes, facet.bugfixes]]),
        ),
      );

    it('chaque tuile compte ce que la vue garde sur sa seule clé, rôle compris', () => {
      const recap = roleRecap();
      for (const role of ['killer', 'survivor'] as const) {
        for (const row of facetRows(recap, role)) {
          for (const facet of row.facets) {
            const kept = filterRecap(recap, { ...NO_FILTERS, role, elements: [facet.element.key] });
            expect([facet.changes, facet.bugfixes]).toEqual([kept.changeCount, kept.bugfixCount]);
          }
        }
      }
    });

    it('une map neutre ne compte sous Survivants que les correctifs qu’ils gardent', () => {
      expect(counts('survivor')[COAL_TOWER.key]).toEqual([1, 0]);
      expect(counts('killer')[COAL_TOWER.key]).toEqual([1, 1]);
      // Le change de rôle survivant qui cite The Trapper n'est pas gardé sous Tueurs.
      expect(counts('killer')[TRAPPER.key]).toEqual([2, 3]);
    });

    it('une facette que le rôle vide n’est pas proposée', () => {
      expect(counts('survivor')[HADDONFIELD.key]).toBeUndefined();
      expect(counts('killer')[HADDONFIELD.key]).toEqual([0, 1]);
    });

    it('les deux rôles : les comptes de l’API, tels quels', () => {
      const recap = roleRecap();

      expect(facetRows(recap, 'both').flatMap((row) => row.facets)).toEqual(recap.facets);
    });
  });

  it('un objet de survivant propriétaire d’add-ons a sa rangée ; ses add-ons suivent son rôle', () => {
    const { item, addon } = itemOwnedAddon();
    // Un changement de l'add-on : il compte pour lui et pour son objet propriétaire.
    const recap = sampleRecap({
      items: [itemOf(addon, 'addons', [stepOf(P1030, [blockOf('a-1', P1030, addon)])])],
      bugfixes: [],
      facets: [facetOf(addon, 1), facetOf(item, 1)],
    });
    const rows = (role: 'killer' | 'survivor' | 'both') =>
      facetRows(recap, role).map((row) => [row.kind, row.facets.map((facet) => facet.element.key)]);

    expect(rows('both')).toEqual([
      ['addon', [addon.key]],
      ['item', [item.key]],
    ]);
    expect(rows('survivor')).toEqual(rows('both'));
    expect(rows('killer')).toEqual([]);
    expect(parseFacetKey(item.key)).toEqual({ kind: 'item', slug: 'fog-vial' });
  });

  it('garde l’ordre de l’API dans une rangée', () => {
    const blight = elementRef({ key: 'killer:the-blight', kind: 'killer', role: 'killer' });
    const recap = sampleRecap({ facets: [facetOf(blight, 1), facetOf(TRAPPER, 2)] });

    expect(facetRows(recap, 'both')[0].facets.map((facet) => facet.element.key)).toEqual([
      blight.key,
      TRAPPER.key,
    ]);
  });

  it('sélection : ordre du choix, clé inconnue de la période gardée, jamais nommée par sa clé', () => {
    expect(selectedElements(sampleRecap(), [COAL_TOWER.key, 'killer:the-nurse'])).toEqual([
      { key: COAL_TOWER.key, element: COAL_TOWER, kind: COAL_TOWER.kind, label: 'Coal Tower' },
      { key: 'killer:the-nurse', element: null, kind: 'killer', label: 'The Nurse' },
    ]);
  });

  it('famille d’une clé : son préfixe s’il est un type connu, même hors facettes', () => {
    expect(keyKind('killer:the-nurse')).toBe('killer');
    expect(keyKind('realm:lery')).toBe('realm');
    expect(keyKind('inconnu:quelque-chose')).toBeNull();
    expect(keyKind('constructor:x')).toBeNull();
    expect(keyKind('sans-separateur')).toBeNull();
  });

  it('une clé inconnue de la période prend l’élément lu sur sa fiche', () => {
    const babysitter = elementRef({
      key: 'perk:babysitter',
      slug: 'babysitter',
      name: 'Babysitter',
    });
    const resolved = new Map([[babysitter.key, babysitter]]);

    expect(unknownKeys(sampleRecap(), [COAL_TOWER.key, babysitter.key])).toEqual([babysitter.key]);
    expect(selectedElements(sampleRecap(), [babysitter.key], resolved)).toEqual([
      { key: babysitter.key, element: babysitter, kind: babysitter.kind, label: 'Babysitter' },
    ]);
  });

  it('nom de repli : le slug mis en forme ; seule une clé filtrable se résout', () => {
    expect(keyLabel('perk:hex-no-one-escapes-death')).toBe('Hex No One Escapes Death');
    expect(keyLabel('addon:bad-man-s-last-breath')).toBe('Bad Man S Last Breath');
    expect(parseFacetKey('perk:babysitter')).toEqual({ kind: 'perk', slug: 'babysitter' });
    expect(parseFacetKey('realm:lery')).toBeNull();
    expect(parseFacetKey('perk:')).toBeNull();
  });

  it('bascule : ajoute en fin de sélection, ou retire', () => {
    expect(toggleElement([TRAPPER.key], COAL_TOWER.key)).toEqual([TRAPPER.key, COAL_TOWER.key]);
    expect(toggleElement([TRAPPER.key, COAL_TOWER.key], TRAPPER.key)).toEqual([COAL_TOWER.key]);
  });

  it('passer au rôle opposé retire les éléments de l’autre rôle', () => {
    const keys = [TRAPPER.key, MEG_THOMAS.key, COAL_TOWER.key, 'killer:the-nurse'];

    const roles = keyRoles(sampleRecap());

    expect(keepRole(keys, roles, 'survivor')).toEqual([
      MEG_THOMAS.key,
      COAL_TOWER.key,
      'killer:the-nurse',
    ]);
    expect(keepRole(keys, roles, 'both')).toEqual(keys);
    expect(keepRole(keys, null, 'killer')).toEqual(keys);
  });

  it('sans rôle dans l’URL, un élément choisi de l’autre rôle fait voir les deux rôles', () => {
    const roles = keyRoles(sampleRecap());

    expect(viewRole('survivor', [TRAPPER.key], roles)).toBe('both');
    expect(viewRole('survivor', [MEG_THOMAS.key, COAL_TOWER.key], roles)).toBe('survivor');
    // Une clé hors facettes est neutre : pas de conflit.
    expect(viewRole('killer', ['perk:babysitter'], roles)).toBe('killer');
    expect(viewRole('both', [TRAPPER.key], roles)).toBe('both');
  });
});
