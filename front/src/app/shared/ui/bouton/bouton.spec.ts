import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideTestEnvironment } from '../../../../testing/test-providers';
import { Button, type ButtonVariant } from './bouton';

@Component({
  imports: [Button],
  template: `<app-bouton
    [variant]="variant()"
    [unavailable]="unavailable()"
    (activated)="clicks = clicks + 1"
    >Réessayer</app-bouton
  >`,
})
class Host {
  readonly variant = signal<ButtonVariant>('primary');
  readonly unavailable = signal(false);
  clicks = 0;
}

describe('Button', () => {
  async function setup() {
    TestBed.configureTestingModule({ providers: provideTestEnvironment() });
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    return { fixture, button: fixture.nativeElement.querySelector('button') as HTMLButtonElement };
  }

  it('rend un vrai bouton de la charte', async () => {
    const { button } = await setup();

    expect(button.type).toBe('button');
    expect(button.className).toBe('pr-btn pr-btn--principal');
    expect(button.textContent?.trim()).toBe('Réessayer');
  });

  it('reste focalisable mais inerte quand l’action est indisponible', async () => {
    const { fixture, button } = await setup();
    fixture.componentInstance.unavailable.set(true);
    await fixture.whenStable();

    button.click();

    expect(button.disabled).toBe(false);
    expect(button.getAttribute('aria-disabled')).toBe('true');
    expect(fixture.componentInstance.clicks).toBe(0);
  });

  it('émet au clic', async () => {
    const { fixture, button } = await setup();

    button.click();

    expect(fixture.componentInstance.clicks).toBe(1);
  });
});
