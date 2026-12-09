import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  ElementRef,
  inject,
  Injector,
  input,
  linkedSignal,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { IonContent } from '@ionic/angular';
import type { ChangeBlock, NoteKind, SourceRef } from '../../core/api/contract';
import { errorOf, loadedOf, resourceLoadState } from '../../core/data/load-state';
import { PatchesService } from '../../core/data/patches-service';
import { DOT } from '../../core/format/format';
import { Formatter } from '../../core/format/formatter';
import { COMMON_I18N } from '../../core/i18n/common.i18n';
import { I18nService, injectMessages } from '../../core/i18n/i18n';
import { Labels } from '../../core/labels/labels';
import { MediaUrl } from '../../core/media/media-url';
import { AppLinks } from '../../core/navigation/app-links';
import { PageBar } from '../../shared/layout/barre/barre';
import { CategoryHeader } from '../../shared/ui/en-tete-categorie/en-tete-categorie';
import { patchCounts } from '../../shared/ui/element-chronologie/patch-summary';
import { PatchTag } from '../../shared/ui/etiquette-patch/etiquette-patch';
import { OfflineBanner } from '../../shared/ui/etats/bandeau-hors-ligne';
import { ErrorState } from '../../shared/ui/etats/etat-erreur';
import { EmptyState } from '../../shared/ui/etats/etat-vide';
import { Skeleton, type SkeletonShape } from '../../shared/ui/etats/squelette';
import { Glyph } from '../../shared/ui/icone/icone';
import { SourceReference } from '../../shared/ui/reference-source/reference-source';
import { PATH_SEPARATOR } from '../../shared/ui/reference-source/source-label';
import {
  blockElement,
  buildPatchParts,
  citedElements,
  type FoldedRole,
  initiallyExpanded,
  isSectionNote,
  noteAsSource,
  type PatchPart,
} from './patch-parts';
import { type CardModel, PatchSections, type SectionModel } from './patch-sections';
import { PATCH_I18N } from './patch.i18n';

const SKELETON: readonly SkeletonShape[] = ['line', 'title', 'line', 'card', 'card'];

type PartModel = PatchPart & {
  readonly headingId: string;
  readonly contentId: string;
  readonly models: readonly SectionModel[];
};

let nextInstance = 0;

/**
 * E3 — Détail d'un patch (`patch/:patchId`, UC2, F5, F9). La note se lit dans son ordre d'origine :
 * changements ouverts par catégorie, correctifs, deltas PTB, problèmes connus et informations
 * repliés. `?changement=<id>` ouvre le repli du bloc visé, le fait défiler et lui donne le focus.
 */
@Component({
  selector: 'app-patch-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    IonContent,
    RouterLink,
    PageBar,
    PatchTag,
    PatchSections,
    CategoryHeader,
    SourceReference,
    Glyph,
    OfflineBanner,
    ErrorState,
    EmptyState,
    Skeleton,
  ],
  templateUrl: './patch.page.html',
  styles: `
    .app-patch-entete {
      display: grid;
      gap: var(--espace-2);

      .app-patch-type {
        justify-self: start;
      }
    }

    .app-patch-date {
      display: flex;
      flex-wrap: wrap;
      align-items: baseline;
      gap: var(--espace-2);
      margin: 0;

      time {
        font: 700 12px/16px var(--font-texte);
        letter-spacing: 0.05em;
        text-transform: uppercase;
        color: var(--texte-doux);
      }
    }

    .app-patch-keyart {
      display: block;
      width: 100%;
      height: auto;
      aspect-ratio: 16 / 9;
      object-fit: cover;
      border-radius: var(--rayon-media);
      box-shadow: var(--ombre-interne);
    }

    .app-patch-liens {
      display: flex;
      flex-wrap: wrap;
      gap: var(--espace-2);
    }

    .app-patch-titre-section {
      margin: 0;
    }

    .app-repli__contenu {
      display: grid;
      gap: var(--espace-3);

      &[hidden] {
        display: none;
      }
    }

    .app-repli-titre {
      margin: 0;
      font: inherit;
    }

    .app-patch-note:focus {
      outline: 2px solid var(--focus);
      outline-offset: 2px;
    }

    .app-voisins {
      display: flex;
      flex-wrap: wrap;
      justify-content: space-between;
      gap: var(--espace-2);
    }
  `,
})
export class PatchPage {
  private readonly patchesService = inject(PatchesService);
  protected readonly labels = inject(Labels);
  private readonly links = inject(AppLinks);
  private readonly media = inject(MediaUrl);
  private readonly router = inject(Router);
  private readonly host: ElementRef<HTMLElement> = inject(ElementRef);
  private readonly injector = inject(Injector);
  private readonly language = inject(I18nService).language;
  protected readonly format = inject(Formatter);
  protected readonly m = injectMessages(PATCH_I18N);
  protected readonly common = injectMessages(COMMON_I18N);
  protected readonly skeleton = SKELETON;
  protected readonly dot = DOT;
  /** Préfixe des identifiants : plusieurs détails peuvent coexister dans la pile Ionic. */
  protected readonly uid = `patch-${++nextInstance}`;
  protected readonly backHref = this.links.currentTabUrl();

  /**
   * Identifiant stable de l'API (« 10.3.0 », « 10.3.0-ptb »), lié depuis la route. Non requis :
   * ion-router-outlet lie les paramètres juste après la création de la page.
   */
  readonly patchId = input('');
  /** Paramètre de requête `changement` : bloc à montrer. */
  readonly changement = input<string | null>(null);

  private readonly resource = rxResource({
    params: () => this.patchId() || undefined,
    stream: ({ params }) => this.patchesService.detail(params),
  });
  private readonly view = resourceLoadState(this.resource);
  protected readonly loaded = computed(() => loadedOf(this.view()));
  protected readonly error = computed(() => errorOf(this.view()));
  protected readonly notFound = computed(() => this.error()?.is('not-found') ?? false);

  protected readonly detail = computed(() => this.loaded()?.data ?? null);

  // ---------- En-tête ----------

  protected readonly name = computed(() => {
    const detail = this.detail();
    return detail === null ? null : this.labels.patchName(detail.patch);
  });
  protected readonly dateLabel = computed(() => {
    const patch = this.detail()?.patch;
    if (patch === undefined) {
      return '';
    }
    const date = this.format.date(patch.date);
    return patch.channel === 'ptb' ? this.m().ptbDate(date) : date;
  });
  protected readonly keyart = computed(() => {
    const patch = this.detail()?.patch;
    return patch?.type === 'chapter' ? this.media.resolve(patch.keyart) : null;
  });
  /** Une key art en échec est omise, sans nouvel essai. */
  protected readonly keyartFailed = linkedSignal({ source: this.keyart, computation: () => false });
  protected readonly summary = computed(() => {
    const patch = this.detail()?.patch;
    if (patch === undefined) {
      return '';
    }
    const parts = patchCounts(patch, (value) => this.format.number(value), this.common());
    const lang = this.language();
    const categories = patch.categories
      .filter((category) => category.count > 0)
      .map((category) => this.labels.category(category.key).toLocaleLowerCase(lang));
    if (categories.length > 0) {
      parts.push(categories.join(', '));
    }
    return parts.join(DOT);
  });
  /** PTB : avertissement et lien vers le live ; live issu d'une PTB : lien vers la PTB. */
  protected readonly related = computed(() => {
    const patch = this.detail()?.patch;
    if (patch === undefined) {
      return null;
    }
    const isPtb = patch.channel === 'ptb';
    const target = isPtb ? patch.relatedLiveId : patch.relatedPtbId;
    return {
      warning: isPtb,
      link: target === null ? null : this.links.patch(target),
      label: isPtb ? this.m().seeLive : this.m().seePtb,
    };
  });

  // ---------- Notes d'origine ----------

  protected readonly notes = computed(() => {
    const detail = this.detail();
    if (detail === null) {
      return [];
    }
    return detail.notes.map((note) => ({
      id: note.id,
      anchorId: this.noteAnchorId(note.id),
      kind: this.noteKindLabel(note.kind),
      title: note.title,
      source: noteAsSource(note, detail.patch),
    }));
  });

  // ---------- Sections ----------

  private readonly parts = computed(() => {
    const detail = this.detail();
    return detail === null ? [] : buildPatchParts(detail);
  });
  protected readonly partModels = computed<PartModel[]>(() =>
    this.parts().map((part) => ({
      ...part,
      headingId: `${this.uid}-${part.key}-titre`,
      contentId: `${this.uid}-${part.key}-contenu`,
      models: part.sections.map((section) => ({
        title: section.path.join(PATH_SEPARATOR),
        cards: section.blocks.map((block) => this.cardModel(block, isSectionNote(block, section))),
      })),
    })),
  );
  protected readonly expanded = linkedSignal<ReadonlySet<string>>(() =>
    initiallyExpanded(this.parts(), this.changement()),
  );

  protected readonly neighbours = computed(() => {
    const detail = this.detail();
    if (detail === null) {
      return [];
    }
    return [
      { ref: detail.previous, label: this.m().previous },
      { ref: detail.next, label: this.m().next },
    ].flatMap(({ ref, label }) =>
      ref === null
        ? []
        : [{ id: ref.id, label, version: ref.version, link: this.links.patch(ref.id) }],
    );
  });

  private focusedFor: string | null = null;

  constructor() {
    // Page poussée : le focus va au titre, ou au changement visé, une fois par patch et par cible.
    effect(() => {
      const detail = this.detail();
      const target = this.changement();
      if (detail === null) {
        return;
      }
      const key = `${detail.patch.id}|${target ?? ''}`;
      if (key === this.focusedFor) {
        return;
      }
      this.focusedFor = key;
      afterNextRender(() => this.moveFocus(target), { injector: this.injector });
    });
  }

  protected isExpanded(key: string): boolean {
    return this.expanded().has(key);
  }

  protected toggle(key: string): void {
    this.expanded.update((current) => {
      const next = new Set(current);
      if (!next.delete(key)) {
        next.add(key);
      }
      return next;
    });
  }

  protected roleLabel(role: FoldedRole): string {
    const m = this.m();
    switch (role) {
      case 'bugfix':
        return m.roleBugfix;
      case 'ptb-delta':
        return m.rolePtbDelta;
      case 'ptb-fix':
        return m.rolePtbFix;
      case 'known-issue':
        return m.roleKnownIssue;
      case 'meta':
        return m.roleMeta;
    }
  }

  protected countNoun(part: PatchPart): string {
    return part.kind === 'folded' && (part.role === 'bugfix' || part.role === 'ptb-fix')
      ? this.common().fixNoun(part.blockCount)
      : this.common().changeNoun(part.blockCount);
  }

  protected retry(): void {
    this.resource.reload();
  }

  protected backToTimeline(): void {
    const link = this.links.tab('chronologie');
    void this.router.navigate(link.commands, { queryParams: link.queryParams });
  }

  /**
   * Source d'un bloc dont la note n'est plus en ligne : la copie archivée de la note est décrite
   * dans « Notes d'origine », sur cette même page.
   */
  protected showNote(source: SourceRef): void {
    this.focusAnchor(this.noteAnchorId(source.noteId));
  }

  private cardModel(block: ChangeBlock, note: boolean): CardModel {
    const element = blockElement(block);
    return {
      block,
      note,
      anchorId: this.blockAnchorId(block.id),
      elementLink: element === null ? null : this.links.element(element),
      cited: citedElements(block).map((cited) => ({
        element: cited,
        link: this.links.element(cited),
      })),
    };
  }

  private noteKindLabel(kind: NoteKind): string {
    const m = this.m();
    switch (kind) {
      case 'main':
        return m.noteMain;
      case 'hotfix':
        return m.noteHotfix;
      case 'ptb-to-live':
        return m.notePtbToLive;
      case 'release-info':
        return m.noteReleaseInfo;
    }
  }

  private blockAnchorId(blockId: string): string {
    return `${this.uid}-changement-${blockId}`;
  }

  private noteAnchorId(noteId: string): string {
    return `${this.uid}-note-${noteId}`;
  }

  private moveFocus(target: string | null): void {
    if (target !== null && this.focusAnchor(this.blockAnchorId(target))) {
      return;
    }
    this.host.nativeElement.querySelector<HTMLElement>('h1')?.focus({ preventScroll: true });
  }

  private focusAnchor(id: string): boolean {
    // `changement` vient de l'URL : guillemets et barres obliques inverses échappés.
    const selector = `[id="${id.replace(/["\\]/g, '\\$&')}"]`;
    const anchor = this.host.nativeElement.querySelector<HTMLElement>(selector);
    if (anchor === null) {
      return false;
    }
    anchor.scrollIntoView?.({ block: 'center' });
    anchor.focus({ preventScroll: true });
    return true;
  }
}
