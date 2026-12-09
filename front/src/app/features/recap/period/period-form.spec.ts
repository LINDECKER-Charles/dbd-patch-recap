import { TestBed } from '@angular/core/testing';
import { patchRef } from '../../../../testing/fixtures';
import { provideTestEnvironment, textOf, useLanguage } from '../../../../testing/test-providers';
import { NBSP } from '../../../core/format/format';
import { CLOCK } from '../../../core/time/clock';
import type { PeriodSelection } from './period';
import { PeriodForm } from './period-form';

async function renderForm(inputs: Record<string, unknown> = {}) {
  TestBed.configureTestingModule({
    providers: [
      ...provideTestEnvironment(),
      { provide: CLOCK, useValue: () => new Date('2026-12-08T10:00:00Z') },
    ],
  });
  useLanguage('fr');
  const fixture = TestBed.createComponent(PeriodForm);
  for (const [name, value] of Object.entries(inputs)) {
    fixture.componentRef.setInput(name, value);
  }
  await fixture.whenStable();
  const root = fixture.nativeElement as HTMLElement;
  const submitted: PeriodSelection[] = [];
  fixture.componentInstance.submitted.subscribe((selection) => submitted.push(selection));
  return { fixture, root, submitted };
}

function typeInto(input: HTMLInputElement, value: string): void {
  input.value = value;
  input.dispatchEvent(new Event('input'));
}

function submitButton(root: HTMLElement): HTMLButtonElement {
  return root.querySelector('button[type="submit"]') as HTMLButtonElement;
}

describe('PeriodForm', () => {
  it('bloque l’envoi tant que le début manque, puis retient la dernière partie', async () => {
    const { fixture, root, submitted } = await renderForm();
    const start = root.querySelector('input[type="date"]') as HTMLInputElement;

    expect(start.getAttribute('max')).toBe('2026-12-08');
    expect(submitButton(root).disabled).toBe(true);
    expect(root.querySelector('.app-erreur')).toBeNull();

    typeInto(start, '2026-09-15');
    await fixture.whenStable();
    expect(submitButton(root).disabled).toBe(false);
    expect((root.querySelector('input[type="checkbox"]') as HTMLInputElement).checked).toBe(true);

    submitButton(root).click();
    expect(submitted).toEqual([{ from: '2026-09-15', to: undefined, remember: true }]);
  });

  it('explique une date future et la relie au champ', async () => {
    const { fixture, root } = await renderForm();
    const start = root.querySelector('input[type="date"]') as HTMLInputElement;

    typeInto(start, '2027-01-01');
    await fixture.whenStable();

    const error = root.querySelector('.app-erreur') as HTMLElement;
    expect(textOf(error)).toBe('Cette date est dans le futur.');
    expect(start.getAttribute('aria-invalid')).toBe('true');
    expect(start.getAttribute('aria-describedby')).toContain(error.id);
  });

  it('remplit le début depuis un raccourci ou la dernière partie', async () => {
    const { fixture, root } = await renderForm({ lastPlayed: '2026-08-01' });
    const start = root.querySelector('input[type="date"]') as HTMLInputElement;
    expect(start.value).toBe('2026-08-01');

    const threeMonths = [...root.querySelectorAll<HTMLButtonElement>('.pr-puce')].find(
      (button) => textOf(button) === '3 mois',
    );
    threeMonths?.click();
    await fixture.whenStable();
    expect(start.value).toBe('2026-09-08');
    expect(threeMonths?.getAttribute('aria-pressed')).toBe('true');

    (root.querySelector('.app-periode__derniere') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(start.value).toBe('2026-08-01');
  });

  it('choisit une version live et ne propose pas de la retenir', async () => {
    const versions = [
      patchRef({ id: '10.3.0', version: '10.3.0', date: '2026-11-18' }),
      patchRef({ id: '10.2.0', version: '10.2.0', date: '2026-10-01' }),
    ];
    const { fixture, root, submitted } = await renderForm({ versions });

    (root.querySelectorAll('.pr-role__opt')[1] as HTMLButtonElement).click();
    await fixture.whenStable();
    const select = root.querySelector('select') as HTMLSelectElement;
    expect([...select.options].map((option) => textOf(option))).toEqual([
      '—',
      `10.3.0${NBSP}·${NBSP}18${NBSP}nov.${NBSP}2026`,
      `10.2.0${NBSP}·${NBSP}1${NBSP}oct.${NBSP}2026`,
    ]);
    expect(root.querySelector('input[type="checkbox"]')).toBeNull();

    select.value = '10.2.0';
    select.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    submitButton(root).click();

    expect(submitted).toEqual([{ fromVersion: '10.2.0', to: undefined, remember: false }]);
  });

  it('propose la dernière partie aussi en mode version', async () => {
    const { fixture, root } = await renderForm({ lastPlayed: '2026-08-01' });

    (root.querySelectorAll('.pr-role__opt')[1] as HTMLButtonElement).click();
    await fixture.whenStable();
    (root.querySelector('.app-periode__derniere') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect((root.querySelector('input[type="date"]') as HTMLInputElement).value).toBe('2026-08-01');
  });
});
