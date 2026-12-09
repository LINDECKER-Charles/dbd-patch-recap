import {
  type EnvironmentProviders,
  inject,
  makeEnvironmentProviders,
  provideAppInitializer,
} from '@angular/core';
import { environment } from '../../../environments/environment';
import { UmamiTracker } from '../analytics/umami-tracker';
import { isPackagedShell } from '../platform/packaged-shell';
import { APP_CONFIG } from './app-config';
import { AppConfigStore, loadAppConfig } from './app-config-loader';

/** Charge /config.json avant l'amorçage, puis branche la mesure d'audience si elle est configurée. */
export function provideAppConfig(): EnvironmentProviders {
  return makeEnvironmentProviders([
    { provide: APP_CONFIG, useFactory: () => inject(AppConfigStore).value },
    provideAppInitializer(async () => {
      const store = inject(AppConfigStore);
      const tracker = inject(UmamiTracker);
      store.set(await loadAppConfig(environment.config, { packaged: isPackagedShell() }));
      tracker.install(store.value);
    }),
  ]);
}
