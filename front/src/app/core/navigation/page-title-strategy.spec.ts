import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { provideRouter, Router, TitleStrategy } from '@angular/router';
import { provideTestEnvironment, useLanguage } from '../../../testing/test-providers';
import { routes } from '../../app.routes';
import { PAGE_TITLES_I18N, PageTitleStrategy } from './page-title-strategy';

@Component({ template: '' })
class Blank {}

describe('PageTitleStrategy', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        ...provideTestEnvironment(),
        provideRouter([
          { path: 'chronologie', title: 'chronologie', component: Blank },
          { path: 'sans-titre', component: Blank },
        ]),
        { provide: TitleStrategy, useClass: PageTitleStrategy },
      ],
    });
    useLanguage('fr');
  });

  it('titre le document par écran et suit la langue', async () => {
    const title = TestBed.inject(Title);
    await TestBed.inject(Router).navigateByUrl('/chronologie');
    expect(title.getTitle()).toBe('Chronologie — DBD Patch Recap');

    useLanguage('en');
    TestBed.tick();
    expect(title.getTitle()).toBe('Timeline — DBD Patch Recap');

    await TestBed.inject(Router).navigateByUrl('/sans-titre');
    expect(title.getTitle()).toBe('DBD Patch Recap');
  });
});

describe('Routes', () => {
  const flatten = (list: typeof routes): typeof routes =>
    list.flatMap((route) => [route, ...flatten(route.children ?? [])]);

  it('n’utilisent que des clés de titre traduites', () => {
    const keys = Object.keys(PAGE_TITLES_I18N.messages.fr);
    const titles = flatten(routes)
      .map((route) => route.title)
      .filter((title) => title !== undefined);

    expect(titles.length).toBeGreaterThan(0);
    for (const title of titles) {
      expect(keys).toContain(title);
    }
  });
});
