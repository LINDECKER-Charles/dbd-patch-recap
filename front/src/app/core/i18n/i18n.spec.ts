import { DOCUMENT } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { CHRONOLOGIE_I18N } from '../../features/chronologie/chronologie.i18n';
import { ELEMENT_I18N } from '../../features/element/element.i18n';
import { PATCH_I18N } from '../../features/patch/patch.i18n';
import { RECAP_I18N } from '../../features/recap/recap.i18n';
import { RECHERCHE_I18N } from '../../features/recherche/recherche.i18n';
import { REGLAGES_I18N } from '../../features/reglages/reglages.i18n';
import { GALERIE_I18N } from '../../shared/ui/galerie-filtres/galerie-filtres.i18n';
import { PAGE_TITLES_I18N } from '../navigation/page-title-strategy';
import { COMMON_I18N } from './common.i18n';
import { detectLanguage, I18nService } from './i18n';
import { defineMessages, type MessageCatalog, type Messages, type MessageValue } from './messages';

const CATALOGS: readonly MessageCatalog<Messages>[] = [
  COMMON_I18N,
  PAGE_TITLES_I18N,
  RECAP_I18N,
  CHRONOLOGIE_I18N,
  PATCH_I18N,
  ELEMENT_I18N,
  RECHERCHE_I18N,
  REGLAGES_I18N,
  GALERIE_I18N,
];

/**
 * Arguments d'essai des messages paramétrés : un même jeu pour tous les paramètres, nombres
 * (pluriels), booléens, textes, type d'élément et listes. Un jeu incompatible avec une signature
 * lève et est écarté ; chaque message doit en accepter au moins un.
 */
const SAMPLE_ARGS: readonly unknown[] = [
  0,
  1,
  2,
  true,
  false,
  '10.3.0',
  'perk',
  ['10.2.0', '10.3.0'],
];

/** Textes que produit un message : lui-même, ou chaque rendu d'une fonction sur les jeux d'essai. */
function renderings(value: MessageValue): string[] {
  if (typeof value === 'string') {
    return [value];
  }
  return SAMPLE_ARGS.flatMap((sample) => {
    try {
      const text: unknown = value(...Array.from({ length: value.length }, () => sample));
      return typeof text === 'string' ? [text] : [];
    } catch {
      return [];
    }
  });
}

/**
 * Ponctuation haute employée comme telle (suivie d'une espace, d'un guillemet fermant ou de la fin)
 * sans espace insécable devant (U+00A0, ou fine U+202F) ; `?!` compte pour un seul signe. Les
 * heures (`18:00`) et les adresses (`?q=`) ne sont pas suivies d'une espace : elles passent.
 */
const FRENCH_HIGH_PUNCTUATION = /(?<![\u00a0\u202f?!])[:;?!](?=[\s\u00bb)?!]|$)/u;

describe('I18nService', () => {
  it('suit la préférence puis la langue du navigateur', () => {
    const i18n = TestBed.inject(I18nService);
    const common = i18n.register(COMMON_I18N);

    expect(i18n.language()).toBe(detectLanguage(navigator));

    i18n.setLanguage('fr');
    expect(common().retry).toBe('Réessayer');

    i18n.setLanguage('en');
    expect(common().retry).toBe('Try again');
  });

  it('pose la langue du document', () => {
    const i18n = TestBed.inject(I18nService);

    i18n.setLanguage('en');
    TestBed.tick();

    expect(TestBed.inject(DOCUMENT).documentElement.lang).toBe('en');
  });

  it('refuse deux dictionnaires sous le même espace de noms', () => {
    const i18n = TestBed.inject(I18nService);
    i18n.register(COMMON_I18N);
    i18n.register(COMMON_I18N);

    expect(() =>
      i18n.register(defineMessages('common', { fr: { a: 'a' }, en: { a: 'a' } })),
    ).toThrow();
  });

  it('retient le premier français ou anglais du navigateur, français sinon', () => {
    expect(detectLanguage({ languages: ['de-DE', 'en-GB', 'fr'], language: 'de-DE' })).toBe('en');
    expect(detectLanguage({ languages: ['fr-CA'], language: 'fr-CA' })).toBe('fr');
    expect(detectLanguage({ languages: ['es'], language: 'es' })).toBe('fr');
    expect(detectLanguage(undefined)).toBe('fr');
  });
});

describe('Dictionnaires', () => {
  it('ont des espaces de noms uniques', () => {
    const namespaces = CATALOGS.map((catalog) => catalog.namespace);

    expect(new Set(namespaces).size).toBe(namespaces.length);
  });

  it.each(CATALOGS.map((catalog) => [catalog.namespace, catalog] as const))(
    '« %s » : mêmes clés, même nature et textes non vides en français et en anglais',
    (_namespace, catalog) => {
      const { fr, en } = catalog.messages;

      expect(Object.keys(en).sort()).toEqual(Object.keys(fr).sort());
      for (const key of Object.keys(fr)) {
        const [french, english] = [fr[key], en[key]];
        expect(typeof english, key).toBe(typeof french);
        if (typeof french === 'string') {
          expect(french.trim(), key).not.toBe('');
          expect(String(english).trim(), key).not.toBe('');
        } else if (typeof french === 'function' && typeof english === 'function') {
          expect(english.length, key).toBe(french.length);
        }
      }
    },
  );

  it.each(CATALOGS.map((catalog) => [catalog.namespace, catalog] as const))(
    '« %s » : espace insécable avant « : ; ? ! » en français',
    (_namespace, catalog) => {
      for (const [key, value] of Object.entries(catalog.messages.fr)) {
        const texts = renderings(value);
        expect(texts.length, `${key} : aucun rendu`).toBeGreaterThan(0);
        for (const text of texts) {
          expect(text, key).not.toMatch(FRENCH_HIGH_PUNCTUATION);
        }
      }
    },
  );
});
