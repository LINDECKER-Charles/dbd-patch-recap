import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ToastController } from '@ionic/angular';
import { provideTestEnvironment, useLanguage } from '../testing/test-providers';
import { notifyNavigationFailure } from './app.config';
import { NetworkStatus } from './core/network/network-status';

describe('notifyNavigationFailure', () => {
  function notify(online: boolean, language: 'fr' | 'en' = 'fr') {
    const present = vi.fn();
    const create = vi.fn().mockResolvedValue({ present });
    TestBed.configureTestingModule({
      providers: [
        ...provideTestEnvironment(),
        { provide: ToastController, useValue: { create } },
        { provide: NetworkStatus, useValue: { online: signal(online) } },
      ],
    });
    useLanguage(language);
    return { create, present };
  }

  it('annonce la page non chargée hors ligne, au lieu d’ignorer le geste', async () => {
    const { create, present } = notify(false);
    TestBed.runInInjectionContext(() => notifyNavigationFailure());
    await vi.waitFor(() => expect(present).toHaveBeenCalled());

    expect(create.mock.calls[0][0].message).toBe(
      "Hors ligne : cette page n'est pas encore chargée. Reconnectez-vous puis réessayez.",
    );
  });

  it('annonce un échec d’ouverture en ligne, dans la langue de l’interface', async () => {
    const { create, present } = notify(true, 'en');
    TestBed.runInInjectionContext(() => notifyNavigationFailure());
    await vi.waitFor(() => expect(present).toHaveBeenCalled());

    expect(create.mock.calls[0][0].message).toBe(
      'This page could not be opened. Please try again.',
    );
  });
});
