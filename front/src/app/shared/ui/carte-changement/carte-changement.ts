import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import type {
  ChangeBlock,
  ElementRef,
  Nature,
  PatchType,
  SourceRef,
} from '../../../core/api/contract';
import { DOT } from '../../../core/format/format';
import { Formatter } from '../../../core/format/formatter';
import { COMMON_I18N } from '../../../core/i18n/common.i18n';
import { I18nService, injectMessages } from '../../../core/i18n/i18n';
import { Labels } from '../../../core/labels/labels';
import type { AppLink } from '../../../core/navigation/app-links';
import { NatureBadge } from '../badge-nature/badge-nature';
import { PatchTag } from '../etiquette-patch/etiquette-patch';
import { ElementIcon } from '../icone-element/icone-element';
import { NoteLines } from '../lignes-note/lignes-note';
import { Picto } from '../picto/picto';
import { CATEGORY_PICTO } from '../picto/pictos';
import { SourceReference } from '../reference-source/reference-source';

/**
 * CarteChangement de la charte : un bloc de note (ou l'état net d'un élément), son élément, ses
 * natures, le type de patch, les lignes d'origine (contexte grisé, notes de développeur
 * étiquetées) et sa source. Le texte n'est jamais reformulé ni tronqué.
 */
@Component({
  selector: 'app-carte-changement',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, ElementIcon, NatureBadge, NoteLines, PatchTag, Picto, SourceReference],
  host: { class: 'app-contents' },
  templateUrl: './carte-changement.html',
})
export class ChangeCard {
  private readonly labels = inject(Labels);
  private readonly format = inject(Formatter);
  private readonly language = inject(I18nService).language;
  protected readonly m = injectMessages(COMMON_I18N);
  protected readonly dot = DOT;

  readonly block = input.required<ChangeBlock>();
  /** Élément affiché ; par défaut le plus précis du chemin du bloc. */
  readonly element = input<ElementRef | null | undefined>(undefined);
  /** Natures affichées ; par défaut celles du bloc (en vue état net : union des étapes). */
  readonly natures = input<readonly Nature[] | null>(null);
  readonly patchType = input<PatchType | null>(null);
  /** Lien vers la fiche de l'élément (le nom devient un lien ; l'icône reste décorative). */
  readonly elementLink = input<AppLink | null>(null);
  /** Nombre d'étapes sur la période ; « Modifiée N fois » à partir de 2, avec `stepsLink`. */
  readonly stepCount = input(1);
  readonly stepsLink = input<AppLink | null>(null);

  readonly archivedSourceRequested = output<SourceRef>();

  protected readonly resolvedElement = computed(() => {
    const explicit = this.element();
    return explicit === undefined ? (this.block().elementPath.at(-1) ?? null) : explicit;
  });
  protected readonly resolvedNatures = computed(() => this.natures() ?? this.block().natures);
  protected readonly removed = computed(() => this.resolvedNatures()[0] === 'removal');
  protected readonly title = computed(
    () => this.resolvedElement()?.name ?? this.block().source.sectionPath.at(-1) ?? null,
  );
  /** Sans élément, la carte porte le pictogramme de sa catégorie, comme son libellé de type. */
  protected readonly categoryPicto = computed(() => CATEGORY_PICTO[this.block().category]);
  protected readonly typeLabel = computed(() => {
    const element = this.resolvedElement();
    return element === null
      ? this.labels.category(this.block().category)
      : this.labels.kind(element.kind);
  });
  protected readonly frenchName = computed(() => {
    const element = this.resolvedElement();
    return this.language() === 'fr' && element?.nameFr && element.nameFr !== element.name
      ? element.nameFr
      : null;
  });
  protected readonly steps = computed(() => {
    const link = this.stepsLink();
    return this.stepCount() >= 2 && link !== null
      ? { link, label: this.m().modifiedTimes(this.format.number(this.stepCount())) }
      : null;
  });
}
