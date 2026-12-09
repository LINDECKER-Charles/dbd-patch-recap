import { Capacitor } from '@capacitor/core';

/** Marque que Tauri pose dans toute page de sa WebView, avant le moindre script de l'app. */
const TAURI_MARKER = '__TAURI_INTERNALS__';

/**
 * Vrai dans une application empaquetée (Capacitor sur mobile, Tauri sur bureau) : sa
 * configuration est celle du build, jamais un /config.json, et son origine n'est pas le site.
 */
export function isPackagedShell(scope: object = globalThis): boolean {
  return Capacitor.isNativePlatform() || isTauriShell(scope);
}

export function isTauriShell(scope: object = globalThis): boolean {
  return TAURI_MARKER in scope;
}
