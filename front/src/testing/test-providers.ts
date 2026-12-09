import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import type { EnvironmentProviders, Provider, Type } from '@angular/core';
import { type ComponentFixture, ComponentFixtureAutoDetect, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { APP_CONFIG, type AppConfig } from '../app/core/config/app-config';
import { type Language, Preferences } from '../app/core/preferences/preferences';
import { KEY_VALUE_BACKEND, MemoryBackend } from '../app/core/storage/key-value-backend';

export const TEST_API_URL = 'https://api.test.local';

export const TEST_APP_CONFIG: AppConfig = {
  apiUrl: TEST_API_URL,
  siteUrl: 'https://site.test.local',
  environment: 'development',
  umamiWebsiteId: '',
};

/**
 * Socle des tests : HTTP simulé, configuration de test, routeur vide, cache en mémoire, détection
 * des changements automatique (comme dans l'app, `whenStable()` suffit à rendre).
 */
export function provideTestEnvironment(): (Provider | EnvironmentProviders)[] {
  return [
    { provide: ComponentFixtureAutoDetect, useValue: true },
    provideHttpClient(),
    provideHttpClientTesting(),
    provideRouter([]),
    { provide: APP_CONFIG, useValue: TEST_APP_CONFIG },
    { provide: KEY_VALUE_BACKEND, useFactory: () => new MemoryBackend() },
  ];
}

/** Fixe la langue de l'interface (jsdom annonce « en-US »). */
export function useLanguage(language: Language): void {
  TestBed.inject(Preferences).setLanguage(language);
}

/** Texte rendu, espaces normalisés (les espaces insécables sont conservés). */
export function textOf(element: Element | null | undefined): string {
  return (element?.textContent ?? '').replace(/[ \t\n\r]+/g, ' ').trim();
}

/** Crée un composant avec ses entrées, langue fixée, rendu stabilisé. */
export async function render<T>(
  component: Type<T>,
  inputs: Readonly<Record<string, unknown>> = {},
  language: Language = 'fr',
): Promise<ComponentFixture<T>> {
  TestBed.configureTestingModule({ providers: provideTestEnvironment() });
  useLanguage(language);
  const fixture = TestBed.createComponent(component);
  for (const [name, value] of Object.entries(inputs)) {
    fixture.componentRef.setInput(name, value);
  }
  await fixture.whenStable();
  return fixture;
}
