import { TestBed } from '@angular/core/testing';
import { DeviceStorage } from '../../core/storage/device-storage';
import { readRecent, RECENT_SEARCHES_LIMIT, RecentSearches } from './recent-searches';

describe('RecentSearches', () => {
  it('garde les dernières recherches, plus récente d’abord, sans doublon', () => {
    const recent = TestBed.inject(RecentSearches);
    for (const term of ['trap', 'nurse', 'Trap', 'déjà vu', 'deja vu', 'a', 'b', 'c']) {
      recent.add(term);
    }

    expect(recent.items()).toEqual(['c', 'b', 'a', 'deja vu', 'Trap']);
    expect(recent.items()).toHaveLength(RECENT_SEARCHES_LIMIT);
  });

  it('ne garde que la forme la plus longue d’une saisie prolongée', () => {
    const recent = TestBed.inject(RecentSearches);
    for (const term of ['tr', 'trap', 'Trapper']) {
      recent.add(term);
    }
    recent.add('trap');

    expect(recent.items()).toEqual(['trap', 'Trapper']);
  });

  it('persiste sur l’appareil et s’efface', () => {
    TestBed.inject(RecentSearches).add('sprint burst');
    const storage = TestBed.inject(DeviceStorage);

    expect(storage.read('recherche.recents.v1')).toEqual(['sprint burst']);

    TestBed.inject(RecentSearches).clear();
    expect(TestBed.inject(RecentSearches).items()).toEqual([]);
    expect(storage.read('recherche.recents.v1')).toBeNull();
  });

  it('ignore une valeur enregistrée invalide', () => {
    expect(readRecent({ trap: true })).toEqual([]);
    expect(readRecent(['trap', 3, ' ', 'nurse'])).toEqual(['trap', 'nurse']);
  });
});
