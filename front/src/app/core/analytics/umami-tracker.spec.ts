import { DOCUMENT } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { TEST_APP_CONFIG } from '../../../testing/test-providers';
import { UMAMI_SCRIPT_PATH, UmamiTracker } from './umami-tracker';

describe('UmamiTracker', () => {
  const websiteId = '0f8fad5b-d9cb-469f-a165-70867728950e';
  let tracker: UmamiTracker;
  let document: Document;

  beforeEach(() => {
    tracker = TestBed.inject(UmamiTracker);
    document = TestBed.inject(DOCUMENT);
  });

  afterEach(() => document.head.querySelectorAll('script').forEach((script) => script.remove()));

  function script(): HTMLScriptElement | null {
    return document.head.querySelector(`script[src="${UMAMI_SCRIPT_PATH}"]`);
  }

  it('injecte le script une seule fois dans un navigateur configuré', () => {
    expect(tracker.install({ ...TEST_APP_CONFIG, umamiWebsiteId: websiteId }, false)).toBe(true);
    expect(tracker.install({ ...TEST_APP_CONFIG, umamiWebsiteId: websiteId }, false)).toBe(false);

    expect(script()?.dataset['websiteId']).toBe(websiteId);
    expect(script()?.defer).toBe(true);
    // La date de dernière partie (`debut`) et la recherche (`q`) ne quittent pas l'appareil.
    expect(script()?.getAttribute('data-exclude-search')).toBe('true');
    expect(script()?.getAttribute('data-exclude-hash')).toBe('true');
    expect(document.head.querySelectorAll('script')).toHaveLength(1);
  });

  it('ne mesure rien sans identifiant ni dans une application empaquetée', () => {
    expect(tracker.install(TEST_APP_CONFIG, false)).toBe(false);
    expect(tracker.install({ ...TEST_APP_CONFIG, umamiWebsiteId: websiteId }, true)).toBe(false);
    expect(script()).toBeNull();
  });
});
