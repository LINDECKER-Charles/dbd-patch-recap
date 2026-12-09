import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { provideTestEnvironment } from '../../../testing/test-providers';
import { normalizeTerm, SEARCH_MAX_LENGTH, SearchService, termLength } from './search-service';

describe('SearchService', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: provideTestEnvironment() });
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  it('compte la longueur en points de code, comme l’API', () => {
    expect(termLength('🔥🔥')).toBe(2);
    expect(termLength(normalizeTerm('🔥'.repeat(SEARCH_MAX_LENGTH + 5)))).toBe(SEARCH_MAX_LENGTH);
    // Une coupe ne sépare jamais une paire de substitution.
    expect(normalizeTerm('🔥'.repeat(SEARCH_MAX_LENGTH + 5))).toBe('🔥'.repeat(SEARCH_MAX_LENGTH));
  });

  it('retire les caractères de contrôle, garde les blancs intérieurs', () => {
    expect(normalizeTerm(' ab\u0000c\td ')).toBe('abc\td');
  });

  it('refuse sans appel réseau un terme que l’API refuserait', async () => {
    const search = TestBed.inject(SearchService);

    await expect(firstValueFrom(search.search('ab\u0000'))).rejects.toMatchObject({
      code: 'invalid-query',
    });
    await expect(firstValueFrom(search.search('a'))).rejects.toMatchObject({
      code: 'invalid-query',
    });
  });

  it('accepte 100 emojis, soit 200 unités UTF-16', () => {
    const search = TestBed.inject(SearchService);
    search.search('🔥'.repeat(SEARCH_MAX_LENGTH)).subscribe();

    TestBed.inject(HttpTestingController)
      .expectOne((request) => request.url.endsWith('/api/search'))
      .flush({ query: '', elements: [], changes: [], patches: [] });
  });
});
