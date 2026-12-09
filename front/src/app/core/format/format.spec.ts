import {
  formatCount,
  formatDateRange,
  formatMonthYear,
  formatNumber,
  formatShortDate,
  formatTimestamp,
  NBSP,
  parseCivilDate,
  plural,
} from './format';

const nbsp = (text: string) => text.replaceAll(' ', NBSP);

describe('Formats', () => {
  it('écrit les dates courtes avec une table de mois figée', () => {
    expect(formatShortDate('2026-09-15', 'fr')).toBe(nbsp('15 sept. 2026'));
    expect(formatShortDate('2026-06-01', 'fr')).toBe(nbsp('1 juin 2026'));
    expect(formatShortDate('2026-07-04', 'fr')).toBe(nbsp('4 juil. 2026'));
    expect(formatShortDate('2026-09-15', 'en')).toBe(nbsp('Sep 15, 2026'));
  });

  it('omet l’année du début d’une période sur une même année', () => {
    expect(formatDateRange('2026-09-15', '2026-12-01', 'fr')).toEqual({
      start: nbsp('15 sept.'),
      end: nbsp('1 déc. 2026'),
    });
    expect(formatDateRange('2025-12-20', '2026-01-10', 'fr').start).toBe(nbsp('20 déc. 2025'));
  });

  it('écrit le mois d’un journal', () => {
    expect(formatMonthYear('2026-12-01', 'fr')).toBe(nbsp('décembre 2026'));
    expect(formatMonthYear('2026-12-01', 'en')).toBe(nbsp('December 2026'));
  });

  it('date un horodatage en UTC', () => {
    expect(formatTimestamp('2026-11-18T23:30:00Z', 'fr')).toBe(nbsp('18 nov. 2026'));
  });

  it('refuse une date civile invalide', () => {
    expect(() => parseCivilDate('2026-02-30')).toThrow();
    expect(() => parseCivilDate('2026-9-1')).toThrow();
  });

  it('groupe les milliers selon la langue', () => {
    expect(formatNumber(1116, 'fr')).toBe(`1${NBSP}116`);
    expect(formatNumber(1116, 'en')).toBe('1,116');
    expect(formatNumber(999, 'fr')).toBe('999');
  });

  it('accorde au singulier jusqu’à 1 en français, à 1 seul en anglais', () => {
    expect(plural(0, 'fr', 'patch', 'patchs')).toBe('patch');
    expect(plural(0, 'en', 'patch', 'patches')).toBe('patches');
    expect(formatCount(1, 'fr', 'changement', 'changements')).toBe(`1${NBSP}changement`);
    expect(formatCount(1250, 'fr', 'changement', 'changements')).toBe(
      `1${NBSP}250${NBSP}changements`,
    );
  });
});
