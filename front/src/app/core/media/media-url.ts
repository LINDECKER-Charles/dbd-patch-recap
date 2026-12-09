import { inject, Injectable } from '@angular/core';
import { ApiClient } from '../api/api-client';
import type { ImageRef } from '../api/contract';

/**
 * URL d'affichage d'une image du contrat. L'API rend `/media/…` (servi par l'image web, ADR 0016)
 * ou `null` ; le préfixe `apiUrl` est indispensable sous Capacitor, où l'origine n'est pas l'API.
 */
@Injectable({ providedIn: 'root' })
export class MediaUrl {
  private readonly api = inject(ApiClient);

  resolve(image: ImageRef | null | undefined): string | null {
    if (!image || image.url.trim() === '') {
      return null;
    }
    if (/^https?:\/\//i.test(image.url)) {
      return image.url;
    }
    return this.api.url(image.url.startsWith('/') ? image.url : `/${image.url}`);
  }
}
