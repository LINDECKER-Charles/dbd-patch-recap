import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideTestEnvironment, TEST_API_URL } from '../../../testing/test-providers';
import { NetworkStatus } from '../network/network-status';
import { ApiClient, REQUEST_TIMEOUT_MS } from './api-client';
import type { ApiError } from './api-error';

describe('ApiClient', () => {
  let api: ApiClient;
  let backend: HttpTestingController;
  let network: NetworkStatus;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: provideTestEnvironment() });
    api = TestBed.inject(ApiClient);
    backend = TestBed.inject(HttpTestingController);
    network = TestBed.inject(NetworkStatus);
  });

  afterEach(() => {
    backend.verify();
    vi.useRealTimers();
  });

  function failure(): { error: ApiError | undefined } {
    const holder: { error: ApiError | undefined } = { error: undefined };
    api.get('/api/recap').subscribe({ error: (cause: ApiError) => (holder.error = cause) });
    return holder;
  }

  it('préfixe apiUrl et omet les paramètres absents', () => {
    let body: unknown;
    api
      .get('/api/recap', {
        from: '2026-09-15',
        fromVersion: undefined,
        to: null,
        includePtb: false,
      })
      .subscribe((value) => (body = value));

    const request = backend.expectOne(`${TEST_API_URL}/api/recap?from=2026-09-15&includePtb=false`);
    request.flush({ ok: true });

    expect(body).toEqual({ ok: true });
    expect(api.url('/media/a.png')).toBe(`${TEST_API_URL}/media/a.png`);
  });

  it('lit le code stable d’un ProblemDetails', () => {
    const holder = failure();
    backend
      .expectOne(`${TEST_API_URL}/api/recap`)
      .flush(
        { title: 'Bad Request', detail: 'from > to', code: 'invalid-interval', traceId: '00-abc' },
        { status: 400, statusText: 'Bad Request' },
      );

    expect(holder.error?.status).toBe(400);
    expect(holder.error?.is('invalid-interval')).toBe(true);
    expect(holder.error?.traceId).toBe('00-abc');
    expect(holder.error?.message).toBe('from > to');
  });

  it('connaît les codes 405 et 500 du contrat', () => {
    const notAllowed = failure();
    backend.expectOne(`${TEST_API_URL}/api/recap`).flush(
      {
        type: 'about:blank',
        title: 'Method Not Allowed',
        status: 405,
        code: 'method-not-allowed',
      },
      { status: 405, statusText: 'Method Not Allowed' },
    );
    const internal = failure();
    backend.expectOne(`${TEST_API_URL}/api/recap`).flush(
      {
        type: 'about:blank',
        title: 'Internal Server Error',
        status: 500,
        code: 'internal-error',
      },
      { status: 500, statusText: 'Internal Server Error' },
    );

    expect(notAllowed.error?.is('method-not-allowed')).toBe(true);
    expect(internal.error?.is('internal-error')).toBe(true);
    expect(internal.error?.isServerFailure).toBe(true);
  });

  it('relit un ProblemDetails arrivé en texte par un relais', () => {
    const holder = failure();
    backend
      .expectOne(`${TEST_API_URL}/api/recap`)
      .flush(JSON.stringify({ code: 'rate-limited' }), { status: 429, statusText: 'Too Many' });

    expect(holder.error?.code).toBe('rate-limited');
  });

  it('classe une réponse sans code comme inattendue', () => {
    const holder = failure();
    backend
      .expectOne(`${TEST_API_URL}/api/recap`)
      .flush('<html>', { status: 502, statusText: 'Bad Gateway' });

    expect(holder.error?.code).toBe('unexpected');
    expect(holder.error?.isServerFailure).toBe(true);
  });

  it('annonce hors ligne quand la requête n’aboutit pas, jamais sur une 5xx', () => {
    const offline = failure();
    backend.expectOne(`${TEST_API_URL}/api/recap`).error(new ProgressEvent('error'));
    expect(offline.error?.isNetworkFailure).toBe(true);
    expect(network.online()).toBe(false);

    const server = failure();
    backend
      .expectOne(`${TEST_API_URL}/api/recap`)
      .flush(null, { status: 503, statusText: 'Unavailable' });
    expect(server.error?.isNetworkFailure).toBe(false);
    expect(network.online()).toBe(true);
  });

  it('abandonne une requête trop longue et la traite comme une coupure', () => {
    vi.useFakeTimers();
    const holder = failure();
    const request = backend.expectOne(`${TEST_API_URL}/api/recap`);

    vi.advanceTimersByTime(REQUEST_TIMEOUT_MS);

    expect(request.cancelled).toBe(true);
    expect(holder.error?.code).toBe('network-unavailable');
  });
});
