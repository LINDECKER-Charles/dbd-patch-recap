import { TestBed } from '@angular/core/testing';
import { DEFAULT_PREFERENCES, Preferences, readPreferences } from './preferences';

const STORAGE_KEY = 'dbdrecap.preferences.v1';

describe('Preferences', () => {
  it('part des valeurs par défaut', () => {
    expect(TestBed.inject(Preferences).current()).toEqual(DEFAULT_PREFERENCES);
  });

  it('enregistre chaque réglage sur l’appareil', () => {
    const preferences = TestBed.inject(Preferences);

    preferences.setLastPlayed('2026-09-15');
    preferences.setLanguage('en');
    preferences.setPreferredRole('killer');
    preferences.setShowPtb(true);

    expect(JSON.parse(localStorage.getItem(STORAGE_KEY) ?? 'null')).toEqual({
      lastPlayed: '2026-09-15',
      language: 'en',
      preferredRole: 'killer',
      showPtb: true,
    });
  });

  it('relit les réglages au démarrage', () => {
    localStorage.setItem(
      STORAGE_KEY,
      JSON.stringify({
        lastPlayed: '2026-01-02',
        language: 'fr',
        preferredRole: 'survivor',
        showPtb: false,
      }),
    );

    expect(TestBed.inject(Preferences).current().preferredRole).toBe('survivor');
  });

  it('refuse une date de dernière partie mal formée', () => {
    const preferences = TestBed.inject(Preferences);

    expect(() => preferences.setLastPlayed('15/09/2026')).toThrow();
    preferences.setLastPlayed(null);
    expect(preferences.current().lastPlayed).toBeNull();
  });

  it('écarte un contenu stocké corrompu ou étranger', () => {
    localStorage.setItem(STORAGE_KEY, '{pas du json');
    expect(TestBed.inject(Preferences).current()).toEqual(DEFAULT_PREFERENCES);

    expect(
      readPreferences({
        lastPlayed: 'hier',
        language: 'de',
        preferredRole: 'admin',
        showPtb: 'oui',
      }),
    ).toEqual(DEFAULT_PREFERENCES);
  });

  it('survit à un stockage inaccessible', () => {
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new DOMException('quota', 'QuotaExceededError');
    });
    vi.spyOn(console, 'warn').mockImplementation(() => undefined);
    const preferences = TestBed.inject(Preferences);

    preferences.setShowPtb(true);

    expect(preferences.current().showPtb).toBe(true);
    vi.restoreAllMocks();
  });
});
