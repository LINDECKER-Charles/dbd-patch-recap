import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { netState } from '../../../testing/fixtures';
import { provideTestEnvironment, TEST_API_URL } from '../../../testing/test-providers';
import type { BugfixGroup } from '../api/contract';
import { OfflineCache } from '../storage/offline-cache';
import { ElementsService } from './elements-service';
import { PatchesService } from './patches-service';

describe('Services de données', () => {
  let backend: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: provideTestEnvironment() });
    backend = TestBed.inject(HttpTestingController);
  });

  afterEach(() => backend.verify());

  it('l’état net transmet includePtb et le distingue dans le cache', async () => {
    const elements = TestBed.inject(ElementsService);
    const withPtb = firstValueFrom(
      elements.net('item', 'acid-bottle', { from: '2026-06-01', includePtb: true }),
    );
    backend
      .expectOne(
        `${TEST_API_URL}/api/elements/item/acid-bottle/net?from=2026-06-01&includePtb=true`,
      )
      .flush(netState());
    await withPtb;

    const cache = TestBed.inject(OfflineCache);
    expect(await cache.get('element', 'net:item:acid-bottle:2026-06-01..latest:ptb')).toBeDefined();
    expect(await cache.get('element', 'net:item:acid-bottle:2026-06-01..latest')).toBeUndefined();
  });

  it('charge les correctifs d’un patch et les garde pour le hors ligne', async () => {
    const patches = TestBed.inject(PatchesService);
    const group: BugfixGroup = {
      patch: netState().steps[0].patch,
      topics: [{ key: 'perks', count: 1 }],
      blocks: [],
    };
    const loaded = firstValueFrom(patches.bugfixes('10.3.0'));
    backend.expectOne(`${TEST_API_URL}/api/patches/10.3.0/bugfixes`).flush(group);

    expect((await loaded).data).toEqual(group);
    expect((await TestBed.inject(OfflineCache).get('bugfixes', '10.3.0'))?.value).toEqual(group);
  });
});
