import type { AppConfig } from './app-config';
import { loadAppConfig, parseAppConfig } from './app-config-loader';

const FALLBACK: AppConfig = {
  apiUrl: 'https://fallback.test',
  siteUrl: 'https://fallback.test',
  environment: 'production',
  umamiWebsiteId: '',
};

function respond(body: unknown, status = 200): typeof fetch {
  return vi.fn(
    async () => new Response(JSON.stringify(body), { status }),
  ) as unknown as typeof fetch;
}

describe('Configuration d’exécution', () => {
  beforeEach(() => vi.spyOn(console, 'warn').mockImplementation(() => undefined));
  afterEach(() => vi.restoreAllMocks());

  it('accepte une apiUrl vide (même origine) et retire le slash final', () => {
    expect(
      parseAppConfig(
        {
          apiUrl: '',
          siteUrl: 'https://recap.example/',
          environment: 'staging',
          umamiWebsiteId: '0f8fad5b-d9cb-469f-a165-70867728950e',
        },
        FALLBACK,
      ),
    ).toEqual({
      apiUrl: '',
      siteUrl: 'https://recap.example',
      environment: 'staging',
      umamiWebsiteId: '0f8fad5b-d9cb-469f-a165-70867728950e',
    });
  });

  it('remplace chaque champ invalide par sa valeur de repli', () => {
    expect(
      parseAppConfig(
        { apiUrl: 'javascript:alert(1)', siteUrl: 42, environment: 'qa', umamiWebsiteId: 'ABC' },
        FALLBACK,
      ),
    ).toEqual(FALLBACK);
    expect(parseAppConfig(null, FALLBACK)).toEqual(FALLBACK);
  });

  it('lit /config.json sans cache', async () => {
    const fetchFn = respond({ apiUrl: 'http://localhost:8210', environment: 'development' });

    const config = await loadAppConfig(FALLBACK, { packaged: false, fetchFn });

    expect(config.apiUrl).toBe('http://localhost:8210');
    expect(config.environment).toBe('development');
    expect(fetchFn).toHaveBeenCalledWith(
      '/config.json',
      expect.objectContaining({ cache: 'no-store' }),
    );
  });

  it('retombe sur la configuration du build si le fichier manque ou casse', async () => {
    expect(await loadAppConfig(FALLBACK, { packaged: false, fetchFn: respond({}, 404) })).toEqual(
      FALLBACK,
    );
    const broken = vi.fn(async () => {
      throw new TypeError('network');
    }) as unknown as typeof fetch;
    expect(await loadAppConfig(FALLBACK, { packaged: false, fetchFn: broken })).toEqual(FALLBACK);
  });

  it('ne lit rien dans l’app empaquetée', async () => {
    const fetchFn = respond({ apiUrl: 'https://autre.test' });

    expect(await loadAppConfig(FALLBACK, { packaged: true, fetchFn })).toBe(FALLBACK);
    expect(fetchFn).not.toHaveBeenCalled();
  });
});
