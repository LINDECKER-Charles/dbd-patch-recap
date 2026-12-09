import type { CapacitorConfig } from '@capacitor/cli';

/** Émulateur ou appareil de développement : la WebView sert l'app en http pour joindre la pile locale. */
const isLocalNative = process.env['CAP_ENV'] === 'local';

const config: CapacitorConfig = {
  appId: 'com.lindecker.deadbydaylightrecap',
  appName: 'DBD Patch Recap',
  // Configuration `mobile` d'angular.json : ni /config.json, environnement du canal.
  webDir: 'dist/mobile/browser',
  backgroundColor: '#000000',
  server: {
    ...(isLocalNative ? { androidScheme: 'http' } : {}),
  },
  android: {
    // Aligner le schéma plutôt que lever la garde : jamais de contenu mixte.
    allowMixedContent: false,
  },
};

export default config;
