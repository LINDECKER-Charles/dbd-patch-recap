import { TestBed } from '@angular/core/testing';
import { NetworkStatus } from './network-status';

describe('NetworkStatus', () => {
  afterEach(() => {
    Reflect.deleteProperty(navigator, 'onLine');
    TestBed.resetTestingModule();
  });

  it('part de l’état déclaré par le navigateur', () => {
    Object.defineProperty(navigator, 'onLine', { configurable: true, get: () => false });

    expect(TestBed.inject(NetworkStatus).online()).toBe(false);
  });

  it('suit la coupure puis le retour du réseau', () => {
    const network = TestBed.inject(NetworkStatus);

    window.dispatchEvent(new Event('offline'));
    expect(network.online()).toBe(false);

    window.dispatchEvent(new Event('online'));
    expect(network.online()).toBe(true);
  });

  it('combine le navigateur et le verdict de l’API', () => {
    const network = TestBed.inject(NetworkStatus);

    network.reportUnreachable();
    expect(network.online()).toBe(false);

    network.reportReachable();
    expect(network.online()).toBe(true);
  });

  it('cesse d’écouter le navigateur une fois détruit', () => {
    const network = TestBed.inject(NetworkStatus);
    TestBed.resetTestingModule();

    window.dispatchEvent(new Event('offline'));

    expect(network.online()).toBe(true);
  });
});
