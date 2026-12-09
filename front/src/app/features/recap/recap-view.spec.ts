import { changeLine, elementRef, itemOwnedAddon, patchSummary } from '../../../testing/fixtures';
import type { Category, ChangeBlock, ElementRef, Recap } from '../../core/api/contract';
import type { RoleFilter } from '../../core/preferences/preferences';
import {
  bugfixesExpanded,
  bugfixGroups,
  bugfixKeys,
  bugfixSections,
  bugfixTopic,
  chronoGroups,
  compareVersions,
  filterBugfixBlocks,
  filterRecap,
  gapsWithin,
  isEmptyRecap,
  isFiltered,
  keyRoles,
  mergeBlocks,
  netGroups,
  NO_FILTERS,
  presentCategories,
  presentNatures,
  type RecapFilters,
  roleMatches,
  visibleNewElements,
} from './recap-view';
import {
  BEAR_TRAP,
  blockOf,
  COAL_TOWER,
  facetOf,
  MEG_THOMAS,
  itemOf,
  P1020,
  P1030,
  P1031,
  sampleBugfixGroup,
  sampleRecap,
  SPRINT_BURST,
  stepOf,
  TRAPPER,
} from './testing/recap-fixtures';

const loadedFixIds = (recapFilters: RecapFilters) =>
  filterBugfixBlocks(sampleBugfixGroup().blocks, recapFilters, keyRoles(sampleRecap())).map(
    (block) => block.id,
  );

const filters = (overrides: Partial<RecapFilters>): RecapFilters => ({
  ...NO_FILTERS,
  ...overrides,
});

describe('Dérivations du récap', () => {
  describe('filtres', () => {
    it('compte les blocs de changement et de correctif, sans filtre', () => {
      const filtered = filterRecap(sampleRecap(), NO_FILTERS);

      expect(filtered.changeCount).toBe(5);
      expect(filtered.bugfixCount).toBe(2);
      expect(filtered.items.map(({ item }) => item.key)).toEqual([
        BEAR_TRAP.key,
        SPRINT_BURST.key,
        'map:coal-tower',
      ]);
    });

    it('un élément neutre apparaît pour chaque rôle', () => {
      expect(roleMatches('killer', null)).toBe(true);
      expect(roleMatches('survivor', null)).toBe(true);
      expect(roleMatches('survivor', 'killer')).toBe(false);

      const killers = filterRecap(sampleRecap(), filters({ role: 'killer' }));
      expect(killers.items.map(({ item }) => item.key)).toEqual([BEAR_TRAP.key, 'map:coal-tower']);
      // Correctif de Sprint Burst (survivant) écarté ; correctif sans élément gardé.
      expect(loadedFixIds(filters({ role: 'killer' }))).toEqual(['f-2']);
    });

    it('juge la nature bloc par bloc et combine les groupes (ET entre, OU dans)', () => {
      const buffs = filterRecap(sampleRecap(), filters({ natures: ['buff', 'rework'] }));
      expect(buffs.items.map(({ item }) => item.key)).toEqual([BEAR_TRAP.key, SPRINT_BURST.key]);
      expect(buffs.changeCount).toBe(2);
      expect(buffs.bugfixCount).toBe(0);

      const survivorsBuffs = filterRecap(
        sampleRecap(),
        filters({ natures: ['buff', 'rework'], role: 'survivor' }),
      );
      expect(survivorsBuffs.items.map(({ item }) => item.key)).toEqual([SPRINT_BURST.key]);
    });

    it('filtre les correctifs par thème et les changements par catégorie', () => {
      const perks = filterRecap(sampleRecap(), filters({ categories: ['perks'] }));

      expect(perks.items.map(({ item }) => item.key)).toEqual([SPRINT_BURST.key]);
      expect(perks.bugfixes).toEqual([{ patch: P1031, count: 1 }]);
      expect(perks.bugfixCount).toBe(1);
      expect(loadedFixIds(filters({ categories: ['perks'] }))).toEqual(['f-1']);
    });

    it('la catégorie se juge sur `categories` : un nouvel élément sort aussi sous sa famille', () => {
      const perk = elementRef({ key: 'perk:new-perk', slug: 'new-perk', name: 'New Perk' });
      const fresh = itemOf(
        perk,
        'new-content',
        [stepOf(P1030, [blockOf('n-1', P1030, perk, { category: 'perks' })])],
        { isNew: true },
      );
      const recap = sampleRecap({ items: [fresh] });

      expect(fresh.categories).toEqual(['new-content', 'perks']);
      expect(filterRecap(recap, filters({ categories: ['perks'] })).items).toHaveLength(1);
      expect(filterRecap(recap, filters({ categories: ['new-content'] })).items).toHaveLength(1);
      expect(filterRecap(recap, filters({ categories: ['maps'] })).items).toHaveLength(0);
      expect(presentCategories(recap)).toEqual(['new-content', 'perks', 'ui']);
    });

    it('correctifs : la puce Nature les retient par `fix`, avant même leur chargement', () => {
      expect(filterRecap(sampleRecap(), filters({ natures: ['fix'] })).bugfixCount).toBe(2);
      expect(filterRecap(sampleRecap(), filters({ natures: ['nerf'] })).bugfixes).toEqual([]);
    });

    it('le rôle s’applique aux correctifs non chargés, par les clés de chaque bloc', () => {
      // f-1 : Sprint Burst et Meg Thomas (survivants) ; f-2 : The Trapper (tueur).
      expect(filterRecap(sampleRecap(), filters({ role: 'killer' })).bugfixCount).toBe(1);
      expect(filterRecap(sampleRecap(), filters({ role: 'survivor' })).bugfixCount).toBe(1);
      expect(loadedFixIds(filters({ role: 'survivor' }))).toEqual(['f-1']);
    });

    it('un correctif sans élément, ou dont aucune clé n’a de rôle, vaut pour les deux rôles', () => {
      const neutral = blockOf('f-3', P1031, COAL_TOWER, { role: 'bugfix', natures: ['fix'] });
      const bare = blockOf('f-4', P1031, null, { role: 'bugfix', natures: ['fix'] });
      const roles = keyRoles(sampleRecap());

      expect(filterBugfixBlocks([neutral, bare], filters({ role: 'killer' }), roles)).toHaveLength(
        2,
      );
      expect(
        filterBugfixBlocks([neutral, bare], filters({ role: 'survivor' }), roles),
      ).toHaveLength(2);
    });

    it('un élément retient aussi ceux qu’il possède et les correctifs qui le citent', () => {
      const trapper = filterRecap(sampleRecap(), filters({ elements: [TRAPPER.key] }));

      expect(trapper.items.map(({ item }) => item.key)).toEqual([BEAR_TRAP.key]);
      expect(loadedFixIds(filters({ elements: [TRAPPER.key] }))).toEqual(['f-2']);
    });

    it('un objet propriétaire retient ses add-ons, changements et correctifs', () => {
      const { item, addon } = itemOwnedAddon();
      const changed = itemOf(addon, 'addons', [
        stepOf(P1030, [blockOf('a-1', P1030, addon, { category: 'addons' })]),
      ]);
      const fixed = blockOf('a-2', P1031, addon, { role: 'bugfix', topic: 'addons' });
      const recap = sampleRecap({
        items: [changed],
        facets: [facetOf(addon, 1, 1), facetOf(item, 1, 1)],
        bugfixes: [
          {
            patch: P1031,
            count: 1,
            topics: [{ key: 'addons', count: 1 }],
            keys: [bugfixKeys(fixed)],
            categories: [bugfixTopic(fixed)],
          },
        ],
      });
      const chosen = filters({ elements: [item.key], role: 'survivor' });

      expect(bugfixKeys(fixed)).toEqual([addon.key, item.key]);
      expect(filterRecap(recap, chosen).items.map((entry) => entry.item.key)).toEqual([addon.key]);
      expect(filterRecap(recap, chosen).bugfixCount).toBe(1);
      expect(filterBugfixBlocks([fixed], chosen, keyRoles(recap))).toEqual([fixed]);
      expect(filterRecap(recap, filters({ role: 'killer' })).bugfixCount).toBe(0);
    });

    it('plusieurs éléments : union des changements et des correctifs', () => {
      const chosen = filters({ elements: [TRAPPER.key, COAL_TOWER.key] });
      const filtered = filterRecap(sampleRecap(), chosen);

      expect(filtered.items.map(({ item }) => item.key)).toEqual([BEAR_TRAP.key, COAL_TOWER.key]);
      expect(filtered.changeCount).toBe(3);
      expect(loadedFixIds(filters({ elements: [TRAPPER.key, MEG_THOMAS.key] }))).toEqual([
        'f-1',
        'f-2',
      ]);
    });

    it('correctifs non chargés : comptés bloc par bloc sur `keys`, groupe masqué sans clé choisie', () => {
      const count = (elements: string[]) =>
        filterRecap(sampleRecap(), filters({ elements })).bugfixes;

      expect(count([TRAPPER.key])).toEqual([{ patch: P1031, count: 1 }]);
      expect(count([TRAPPER.key, SPRINT_BURST.key])).toEqual([{ patch: P1031, count: 2 }]);
      // Un élément et son propriétaire citent le même bloc : il ne compte qu'une fois.
      expect(count([SPRINT_BURST.key, MEG_THOMAS.key])).toEqual([{ patch: P1031, count: 1 }]);
      expect(count([BEAR_TRAP.key])).toEqual([]);
    });

    it('thème et élément ensemble : compte replié exact, bloc par bloc', () => {
      // f-1 (perks) cite Sprint Burst, f-2 (ui) The Trapper : aucun bloc ne passe les deux filtres.
      const crossed = filters({ categories: ['ui'], elements: [SPRINT_BURST.key, MEG_THOMAS.key] });
      expect(filterRecap(sampleRecap(), crossed).bugfixes).toEqual([]);
      expect(loadedFixIds(crossed)).toEqual([]);

      const matching = filters({ categories: ['ui'], elements: [TRAPPER.key] });
      expect(filterRecap(sampleRecap(), matching).bugfixes).toEqual([{ patch: P1031, count: 1 }]);
      expect(loadedFixIds(matching)).toEqual(['f-2']);
    });

    it('thème et rôle ensemble : compte replié exact, bloc par bloc', () => {
      // f-1 (perks) est survivant : un thème perks avec le rôle tueur ne garde rien.
      const crossed = filters({ categories: ['perks'], role: 'killer' });
      expect(filterRecap(sampleRecap(), crossed).bugfixCount).toBe(0);
      expect(loadedFixIds(crossed)).toEqual([]);
    });

    it('sait si un filtre est actif', () => {
      expect(isFiltered(NO_FILTERS)).toBe(false);
      expect(isFiltered(filters({ role: 'killer' }))).toBe(true);
      expect(isFiltered(filters({ elements: [TRAPPER.key] }))).toBe(true);
    });
  });

  describe('vue état net', () => {
    it('une carte par élément, dans l’ordre des catégories, état de la dernière étape', () => {
      const groups = netGroups(filterRecap(sampleRecap(), NO_FILTERS));

      expect(groups.map((group) => group.category)).toEqual(['killers', 'perks', 'maps']);
      const sprint = groups[1].cards[0];
      expect(sprint.block.id).toBe('s-2');
      expect(sprint.natures).toEqual(['nerf', 'buff']);
      expect(sprint.patchType).toBe('chapter');
      expect(sprint.stepCount).toBe(2);
    });

    it('compte les changements par catégorie, dans l’unité de l’en-tête', () => {
      const filtered = filterRecap(sampleRecap(), NO_FILTERS);
      const groups = netGroups(filtered);

      expect(groups.map((group) => group.changeCount)).toEqual([2, 2, 1]);
      expect(groups.reduce((sum, group) => sum + group.changeCount, 0)).toBe(filtered.changeCount);
    });

    it('fusionne les blocs d’une même section sans perdre de ligne', () => {
      const [killers] = netGroups(filterRecap(sampleRecap(), NO_FILTERS));

      expect(killers.cards).toHaveLength(1);
      expect(killers.cards[0].block.lines.map((line) => line.text)).toEqual([
        'b-1 text',
        'b-2 text',
      ]);
      expect(killers.cards[0].block.natures).toEqual(['rework', 'comfort']);
    });
  });

  describe('fusion des blocs', () => {
    it('garde une carte par section pour conserver chaque référence', () => {
      const first = blockOf('a', P1030, BEAR_TRAP);
      const other = blockOf('b', P1030, BEAR_TRAP, {
        source: { ...first.source, sectionPath: ['Killers', 'The Trapper'] },
        lines: [changeLine({ text: 'autre section' })],
      });

      const merged = mergeBlocks([first, other]);

      expect(merged).toHaveLength(2);
      expect(merged[1].source.sectionPath).toEqual(['Killers', 'The Trapper']);
    });
  });

  describe('vue chronologique', () => {
    it('regroupe les mêmes changements par patch, dans l’ordre de sortie', () => {
      const recap = sampleRecap();
      const groups = chronoGroups(filterRecap(recap, NO_FILTERS), recap.patches);

      expect(groups.map((group) => group.patch.id)).toEqual(['10.2.0', '10.3.0']);
      expect(groups[0].cards.map((card) => card.block.id)).toEqual(['s-1', 'm-1']);
      expect(groups[1].cards.map((card) => card.block.id)).toEqual(['b-1', 's-2']);
      expect(groups[1].cards.every((card) => card.stepCount === 1)).toBe(true);
    });

    it('ne garde que les blocs retenus par le filtre de nature', () => {
      const recap = sampleRecap();
      const groups = chronoGroups(
        filterRecap(recap, filters({ natures: ['nerf'] })),
        recap.patches,
      );

      expect(groups.map((group) => group.patch.id)).toEqual(['10.2.0']);
      expect(groups[0].cards.map((card) => card.block.id)).toEqual(['s-1']);
    });
  });

  describe('nouveaux éléments', () => {
    const killer = elementRef({
      key: 'killer:the-new',
      kind: 'killer',
      slug: 'the-new',
      name: 'The New',
      role: 'killer',
      owner: null,
    });
    const map = elementRef({ key: 'map:new-map', kind: 'map', slug: 'new-map', role: null });
    const recap = sampleRecap({ newElements: [killer, map] });

    it('suivent le rôle, l’élément, la catégorie et la nature', () => {
      expect(visibleNewElements(recap, NO_FILTERS)).toEqual([killer, map]);
      expect(visibleNewElements(recap, filters({ role: 'survivor' }))).toEqual([map]);
      expect(visibleNewElements(recap, filters({ elements: [killer.key] }))).toEqual([killer]);
      expect(visibleNewElements(recap, filters({ elements: [killer.key, map.key] }))).toEqual([
        killer,
        map,
      ]);
      expect(visibleNewElements(recap, filters({ categories: ['perks'] }))).toEqual([]);
      expect(visibleNewElements(recap, filters({ categories: ['new-content'] }))).toHaveLength(2);
      expect(visibleNewElements(recap, filters({ natures: ['nerf'] }))).toEqual([]);
      expect(visibleNewElements(recap, filters({ natures: ['addition'] }))).toHaveLength(2);
    });

    it('une période qui ne fait qu’ajouter des éléments n’est pas vide', () => {
      expect(isEmptyRecap(sampleRecap({ items: [], bugfixes: [], newElements: [killer] }))).toBe(
        false,
      );
    });
  });

  describe('correctifs', () => {
    it('un groupe replié par patch, dans l’ordre de sortie', () => {
      const recap = sampleRecap();

      expect(bugfixGroups(filterRecap(recap, NO_FILTERS), recap.patches)).toEqual([
        { patch: P1031, count: 2 },
      ]);
    });

    it('blocs chargés : filtrés puis rangés par thème', () => {
      const roles = keyRoles(sampleRecap());
      const sections = bugfixSections(sampleBugfixGroup(), NO_FILTERS, roles);

      expect(sections.map((section) => section.topic)).toEqual(['perks', 'ui']);
      expect(sections.flatMap((section) => section.cards.map((card) => card.patchType))).toEqual([
        'bugfix',
        'bugfix',
      ]);
      expect(bugfixSections(sampleBugfixGroup(), filters({ role: 'killer' }), roles)).toHaveLength(
        1,
      );
    });

    it('repliés par défaut, dépliés si tout est correctif ou si la puce Correctif est active', () => {
      expect(bugfixesExpanded(null, NO_FILTERS, { changeCount: 3, bugfixCount: 2 })).toBe(false);
      expect(bugfixesExpanded(null, NO_FILTERS, { changeCount: 0, bugfixCount: 2 })).toBe(true);
      expect(
        bugfixesExpanded(null, filters({ natures: ['fix'] }), { changeCount: 3, bugfixCount: 2 }),
      ).toBe(true);
      expect(bugfixesExpanded(false, NO_FILTERS, { changeCount: 0, bugfixCount: 2 })).toBe(false);
      expect(bugfixesExpanded(true, NO_FILTERS, { changeCount: 3, bugfixCount: 2 })).toBe(true);
    });
  });

  describe('options et états', () => {
    it('propose les catégories présentes, thèmes des correctifs compris, et celles choisies', () => {
      expect(presentCategories(sampleRecap())).toEqual(['killers', 'perks', 'maps', 'ui']);
      expect(presentCategories(sampleRecap(), ['events'])).toEqual([
        'killers',
        'perks',
        'maps',
        'ui',
        'events',
      ]);
    });

    it('propose les natures présentes, `fix` s’il y a des correctifs, et celles choisies', () => {
      expect(presentNatures(sampleRecap())).toEqual(['buff', 'nerf', 'rework', 'fix', 'comfort']);
      expect(presentNatures(sampleRecap({ bugfixes: [] }))).toEqual([
        'buff',
        'nerf',
        'rework',
        'comfort',
      ]);
      // Une nature absente mais choisie (lien partagé) reste une puce retirable.
      expect(presentNatures(sampleRecap({ items: [], bugfixes: [] }), ['removal'])).toEqual([
        'removal',
      ]);
    });

    it('reconnaît une période sans changement', () => {
      expect(isEmptyRecap(sampleRecap())).toBe(false);
      expect(isEmptyRecap(sampleRecap({ items: [], bugfixes: [] }))).toBe(true);
      expect(
        isEmptyRecap(
          sampleRecap({
            items: [],
            bugfixes: [
              {
                patch: P1031,
                count: 3,
                topics: [{ key: 'other', count: 3 }],
                keys: [[], [], []],
                categories: ['other', 'other', 'other'],
              },
            ],
          }),
        ),
      ).toBe(false);
    });

    it('ordonne les versions, suffixe de lettre compris', () => {
      expect(compareVersions('9.3.1', '9.3.0')).toBeGreaterThan(0);
      expect(compareVersions('10.0.0', '9.3.2')).toBeGreaterThan(0);
      expect(compareVersions('10.2.2b', '10.2.2')).toBeGreaterThan(0);
      expect(compareVersions('10.2.2b', '10.2.3')).toBeLessThan(0);
      expect(compareVersions('10.3.0', '10.3.0')).toBe(0);
    });

    it('ne signale que les trous de couverture situés dans la période', () => {
      const live = (version: string) => patchSummary({ id: version, version, chapterNumber: null });
      const ptb = patchSummary({ id: '9.4.0-ptb', version: '9.4.0', channel: 'ptb', type: 'ptb' });
      const coverage = { ...sampleRecap().coverage, gaps: ['9.3.1', '8.0.1'] };

      expect(
        gapsWithin(sampleRecap({ coverage, patches: [live('9.3.0'), live('9.3.2')] })),
      ).toEqual(['9.3.1']);
      expect(
        gapsWithin(sampleRecap({ coverage, patches: [live('10.0.0'), live('10.3.1')] })),
      ).toEqual([]);
      // Une PTB ne borne pas la période couverte.
      expect(gapsWithin(sampleRecap({ coverage, patches: [live('9.3.2'), ptb] }))).toEqual([]);
      expect(gapsWithin(sampleRecap({ coverage, patches: [] }))).toEqual([]);
    });

    it('place un patch inconnu de la liste après les autres, par date', () => {
      const recap = sampleRecap({ patches: [] });
      const groups = chronoGroups(filterRecap(recap, NO_FILTERS), recap.patches);

      expect(groups.map((group) => group.patch.id)).toEqual([P1020.id, P1030.id]);
    });
  });

  describe('règles du contrat : comptes et facettes', () => {
    const MASTERMIND = elementRef({
      key: 'killer:the-mastermind',
      kind: 'killer',
      slug: 'the-mastermind',
      name: 'The Mastermind',
      role: 'killer',
      owner: null,
    });
    const VIRULENT_BOUND = elementRef({
      key: 'power:virulent-bound',
      kind: 'power',
      slug: 'virulent-bound',
      name: 'Virulent Bound',
      role: 'killer',
      owner: { key: MASTERMIND.key, kind: 'killer', slug: MASTERMIND.slug, name: MASTERMIND.name },
    });
    const fix = (
      id: string,
      topic: Category | null,
      path: ElementRef[],
      mentions: ElementRef[] = [],
    ): ChangeBlock =>
      blockOf(id, P1031, path[0] ?? null, {
        elementPath: path,
        mentions,
        role: 'bugfix',
        category: 'other',
        topic,
        natures: ['fix'],
      });
    // Pouvoir et propriétaire, deux rôles, mention seule, neutre, sans élément, clé hors facettes ;
    // thèmes variés, dont deux sans thème (catégorie du bloc à défaut).
    const blocks = [
      fix('x-1', 'killers', [MASTERMIND, VIRULENT_BOUND]),
      fix('x-2', 'perks', [VIRULENT_BOUND]),
      fix('x-3', 'perks', [SPRINT_BURST], [TRAPPER]),
      fix('x-4', 'survivors', [], [MEG_THOMAS]),
      fix('x-5', 'maps', [COAL_TOWER]),
      fix('x-6', null, []),
      fix(
        'x-7',
        null,
        [],
        [elementRef({ key: 'realm:lery', kind: 'realm', owner: null, role: null })],
      ),
    ];
    const keys = [
      [MASTERMIND.key, VIRULENT_BOUND.key],
      [VIRULENT_BOUND.key, MASTERMIND.key],
      [SPRINT_BURST.key, MEG_THOMAS.key, TRAPPER.key],
      [MEG_THOMAS.key],
      [COAL_TOWER.key],
      [],
      ['realm:lery'],
    ];
    const categories: Category[] = [
      'killers',
      'perks',
      'perks',
      'survivors',
      'maps',
      'other',
      'other',
    ];
    // Élément sans chemin qui ne cite Bear Trap qu'en mention (règle Facettes).
    const mentionOnly = itemOf(null, 'other', [
      stepOf(P1030, [blockOf('c-9', P1030, null, { category: 'other', mentions: [BEAR_TRAP] })]),
    ]);
    const base = sampleRecap();
    const recap: Recap = {
      ...base,
      items: [...base.items, mentionOnly],
      bugfixes: [
        {
          patch: P1031,
          count: blocks.length,
          topics: [
            { key: 'perks', count: 2 },
            { key: 'other', count: 2 },
            { key: 'killers', count: 1 },
            { key: 'survivors', count: 1 },
            { key: 'maps', count: 1 },
          ],
          keys,
          categories,
        },
      ],
      facets: [
        facetOf(MASTERMIND, 0, 2),
        facetOf(TRAPPER, 3, 1),
        facetOf(MEG_THOMAS, 2, 2),
        facetOf(BEAR_TRAP, 3),
        facetOf(VIRULENT_BOUND, 0, 2),
        facetOf(SPRINT_BURST, 2, 1),
        facetOf(COAL_TOWER, 1, 1),
      ],
    };
    const roles = keyRoles(recap);
    const universe = [...recap.facets.map((facet) => facet.element.key), 'realm:lery'];
    const subsets = universe.reduce<string[][]>(
      (all, key) => [...all, ...all.map((subset) => [...subset, key])],
      [[]],
    );
    const ROLES: readonly RoleFilter[] = ['both', 'killer', 'survivor'];
    // Aucun thème, un seul, plusieurs, un absent des blocs.
    const CATEGORY_CHOICES: readonly Category[][] = [
      [],
      ['perks'],
      ['other'],
      ['killers', 'maps'],
      ['survivors', 'other', 'perks'],
      ['addons'],
    ];

    it('`bugfixKeys` et `bugfixTopic` refont `keys` et `categories` sur les blocs chargés', () => {
      expect(blocks.map(bugfixKeys)).toEqual(keys);
      expect(blocks.map(bugfixTopic)).toEqual(categories);
    });

    it('parité : le compte replié égale les blocs chargés retenus, pour toute catégorie, sélection et rôle', () => {
      for (const role of ROLES) {
        for (const chosenCategories of CATEGORY_CHOICES) {
          for (const elements of subsets) {
            const chosen = filters({ role, categories: chosenCategories, elements });
            expect(
              filterRecap(recap, chosen, roles).bugfixCount,
              `${role} ${chosenCategories} ${elements}`,
            ).toBe(filterBugfixBlocks(blocks, chosen, roles).length);
          }
        }
      }
    });

    it('The Mastermind et Virulent Bound choisis ensemble : chaque bloc compte une fois', () => {
      const chosen = filters({ elements: [MASTERMIND.key, VIRULENT_BOUND.key] });
      expect(filterRecap(recap, chosen, roles).bugfixCount).toBe(2);
    });

    it('chaque facette compte ce que garde le filtre sur sa seule clé', () => {
      for (const facet of recap.facets) {
        const filtered = filterRecap(recap, filters({ elements: [facet.element.key] }), roles);
        expect(filtered.changeCount, facet.element.key).toBe(facet.changes);
        expect(filtered.bugfixCount, facet.element.key).toBe(facet.bugfixes);
      }
    });

    it('un item sans élément est retenu par une mention ou le propriétaire d’une mention', () => {
      const keysOf = (elements: string[]) =>
        filterRecap(recap, filters({ elements }), roles).items.map(({ item }) => item.key);

      expect(keysOf([BEAR_TRAP.key])).toEqual([BEAR_TRAP.key, mentionOnly.key]);
      expect(keysOf([TRAPPER.key])).toEqual([BEAR_TRAP.key, mentionOnly.key]);
      expect(keysOf([COAL_TOWER.key])).toEqual([COAL_TOWER.key]);
    });
  });
});
