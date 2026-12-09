import type { AppEnvironment } from './environment.model';

export const environment = {
  production: false,
  config: {
    apiUrl: '',
    siteUrl: 'http://localhost:4200',
    environment: 'development',
    umamiWebsiteId: '',
  },
} satisfies AppEnvironment;
