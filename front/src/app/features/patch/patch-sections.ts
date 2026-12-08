import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { ChangeBlock, ElementRef, SourceRef } from '../../core/api/contract';
import { injectMessages } from '../../core/i18n/i18n';
import type { AppLink } from '../../core/navigation/app-links';
import { ChangeCard } from '../../shared/ui/carte-changement/carte-changement';
import { NoteLines } from '../../shared/ui/lignes-note/lignes-note';
import { PATCH_I18N } from './patch.i18n';

export interface CitedLink {
  readonly element: ElementRef;
  readonly link: AppLink;
}

export interface CardModel {
  readonly block: ChangeBlock;
  /** Note de section (bloc `meta`) : texte seul, sans carte, sans nature ni élément. */
  readonly note: boolean;
  /** Identifiant DOM unique dans la pile Ionic (`?changement=<id>`). */
  readonly anchorId: string;
  readonly elementLink: AppLink | null;
  readonly cited: readonly CitedLink[];
}

export interface SectionModel {
  /** Chemin d'origine de la section, en anglais. */
  readonly title: string;
  readonly cards: readonly CardModel[];
}

/**
 * Sections d'une partie de la note : chemin d'origine (`lang="en"`) puis une carte par bloc, sans
 * type de patch (toute la page est ce patch). Les éléments cités par un correctif sont des liens
 * vers leur fiche.
 */
@Component({
  selector: 'app-patch-sections',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, ChangeCard, NoteLines],
  host: { class: 'app-contents' },
  template: `
    @for (section of sections(); track $index) {
      @if (section.title) {
        <h3 class="pr-legende app-patch-chemin" lang="en">{{ section.title }}</h3>
      }
      <div class="app-cartes">
        @for (card of section.cards; track card.block.id) {
          <div
            class="app-ancre"
            [id]="card.anchorId"
            [attr.tabindex]="card.block.id === target() ? -1 : null"
          >
            @if (card.note) {
              <app-lignes-note [lines]="card.block.lines" />
            } @else {
              <app-carte-changement
                [block]="card.block"
                [elementLink]="card.elementLink"
                (archivedSourceRequested)="archivedSourceRequested.emit($event)"
              />
            }
            @if (card.cited.length > 0) {
              <p class="app-aide app-cites">
                {{ m().cited }}
                @for (cited of card.cited; track cited.element.key; let last = $last) {
                  <a lang="en" [routerLink]="cited.link.commands">{{ cited.element.name }}</a>{{
                    last ? '' : ', '
                  }}
                }
              </p>
            }
          </div>
        }
      </div>
    }
  `,
  styles: `
    .app-patch-chemin {
      margin: 0;
    }

    .app-cites a {
      display: inline-flex;
      align-items: center;
      min-height: var(--cible-tactile);
    }

    .app-ancre {
      display: grid;
      gap: var(--espace-2);

      &:focus {
        outline: 2px solid var(--focus);
        outline-offset: 2px;
      }
    }
  `,
})
export class PatchSections {
  protected readonly m = injectMessages(PATCH_I18N);

  readonly sections = input.required<readonly SectionModel[]>();
  /** Bloc visé par `?changement=<id>` : seul focalisable par programme. */
  readonly target = input<string | null>(null);

  readonly archivedSourceRequested = output<SourceRef>();
}
