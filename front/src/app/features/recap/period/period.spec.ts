import {
  isValidPeriod,
  type PeriodDraft,
  shortcutStart,
  subtractMonths,
  toSelection,
  validatePeriod,
} from './period';

const TODAY = '2026-12-08';
const draft = (overrides: Partial<PeriodDraft>): PeriodDraft => ({
  mode: 'date',
  fromDate: '2026-09-15',
  fromVersion: '',
  toDate: '',
  ...overrides,
});

describe('Période', () => {
  it('accepte un début passé sans fin', () => {
    const errors = validatePeriod(draft({}), TODAY, '2016-06-14');

    expect(errors).toEqual({ from: null, to: null });
    expect(isValidPeriod(errors)).toBe(true);
  });

  it('refuse un début absent, futur ou postérieur à la fin', () => {
    expect(validatePeriod(draft({ fromDate: '' }), TODAY, null).from).toBe('required');
    expect(validatePeriod(draft({ fromDate: '2026-12-09' }), TODAY, null).from).toBe('future');
    expect(
      validatePeriod(draft({ fromDate: '2026-11-01', toDate: '2026-10-01' }), TODAY, null).from,
    ).toBe('after-end');
    expect(validatePeriod(draft({ toDate: '2027-01-01' }), TODAY, null).to).toBe('future');
  });

  it('signale une période entièrement antérieure à la première version', () => {
    expect(
      validatePeriod(draft({ fromDate: '2015-01-01', toDate: '2015-06-01' }), TODAY, '2016-06-14')
        .from,
    ).toBe('before-first');
    expect(validatePeriod(draft({ fromDate: '2015-01-01' }), TODAY, '2016-06-14').from).toBeNull();
  });

  it('exige une version en mode version', () => {
    expect(validatePeriod(draft({ mode: 'version' }), TODAY, null).from).toBe('required');
    expect(
      validatePeriod(draft({ mode: 'version', fromVersion: '10.2.0' }), TODAY, null).from,
    ).toBe(null);
  });

  it('ne retient la dernière partie que pour un début en date', () => {
    expect(toSelection(draft({ toDate: '2026-12-01' }), true)).toEqual({
      from: '2026-09-15',
      to: '2026-12-01',
      remember: true,
    });
    expect(toSelection(draft({ mode: 'version', fromVersion: '10.2.0' }), true)).toEqual({
      fromVersion: '10.2.0',
      to: undefined,
      remember: false,
    });
  });

  it('calcule les raccourcis en mois civils', () => {
    expect(subtractMonths('2026-12-08', 1)).toBe('2026-11-08');
    expect(subtractMonths('2026-03-31', 1)).toBe('2026-02-28');
    expect(subtractMonths('2026-01-15', 12)).toBe('2025-01-15');
    expect(shortcutStart('3m', TODAY, null)).toBe('2026-09-08');
    expect(shortcutStart('all', TODAY, '2022-08-16')).toBe('2022-08-16');
    expect(shortcutStart('all', TODAY, null)).toBeNull();
  });
});
