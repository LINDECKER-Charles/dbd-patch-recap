import { Capacitor } from '@capacitor/core';
import { isPackagedShell, isTauriShell } from './packaged-shell';

describe('isPackagedShell', () => {
  afterEach(() => vi.restoreAllMocks());

  it('reconnaît la WebView Tauri à sa marque', () => {
    expect(isTauriShell({ __TAURI_INTERNALS__: {} })).toBe(true);
    expect(isTauriShell({})).toBe(false);
    expect(isPackagedShell({ __TAURI_INTERNALS__: {} })).toBe(true);
  });

  it('reconnaît une plateforme native Capacitor', () => {
    vi.spyOn(Capacitor, 'isNativePlatform').mockReturnValue(true);
    expect(isPackagedShell({})).toBe(true);
  });

  it('laisse un navigateur ordinaire au site', () => {
    vi.spyOn(Capacitor, 'isNativePlatform').mockReturnValue(false);
    expect(isPackagedShell({})).toBe(false);
    expect(isPackagedShell()).toBe(false);
  });
});
