import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import type { NetState, SourceRef } from '../../../core/api/contract';
import { DOT } from '../../../core/format/format';
import { Formatter } from '../../../core/format/formatter';
import { COMMON_I18N } from '../../../core/i18n/common.i18n';
import { injectMessages } from '../../../core/i18n/i18n';
import { Labels } from '../../../core/labels/labels';
import { NatureBadge } from '../badge-nature/badge-nature';
import { PatchTag } from '../etiquette-patch/etiquette-patch';
import { NoteLines } from '../lignes-note/lignes-note';
import { SourceReference } from '../reference-source/reference-source';

/**
 * EtatNet de la charte (F2) : état au début et à la fin de l'intervalle, puis la chaîne des étapes.
 * Un côté sans texte dit pourquoi (`beforeGap`, `afterGap`) : absent du jeu, non documenté, ou
 * dernier texte complet périmé. Rien n'est reconstruit (ADR 0006).
 */
@Component({
  selector: 'app-etat-net',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [NatureBadge, NoteLines, PatchTag, SourceReference],
  host: { class: 'app-contents' },
  templateUrl: './etat-net.html',
})
export class NetStateView {
  private readonly labels = inject(Labels);
  private readonly format = inject(Formatter);
  protected readonly m = injectMessages(COMMON_I18N);
  protected readonly dot = DOT;

  readonly state = input.required<NetState>();
  /** h1 en page dédiée, h2/h3 dans une liste. */
  readonly headingLevel = input<1 | 2 | 3>(3);
  readonly headingId = input('etat-net-titre');

  readonly archivedSourceRequested = output<SourceRef>();

  protected readonly typeLabel = computed(() => this.labels.kind(this.state().element.kind));
  protected readonly owner = computed(() => this.state().element.owner);
  protected readonly frenchName = computed(() => this.labels.frenchName(this.state().element));
  protected readonly stepCount = computed(() => this.state().steps.length);
  protected readonly countLabel = computed(
    () => `${this.format.number(this.stepCount())} ${this.m().stepNoun(this.stepCount())}`,
  );
  /**
   * Début : la version « Avant » (charte), à défaut la première étape. Fin : la dernière étape, qui
   * peut suivre le dernier texte complet (`after`) quand elle n'a que des lignes partielles.
   */
  protected readonly bounds = computed(() => {
    const { interval, before, after, steps } = this.state();
    const from = interval.fromVersion ?? before?.patch.version ?? steps.at(0)?.patch.version;
    const to = interval.toVersion ?? steps.at(-1)?.patch.version ?? after?.patch.version;
    return from !== undefined && to !== undefined ? { from, to } : null;
  });
  protected readonly beforeMissing = computed(() => {
    const { beforeGap, introducedIn } = this.state();
    const m = this.m();
    if (beforeGap === 'introduced' && introducedIn !== null) {
      return m.netIntroduced(introducedIn.version);
    }
    return beforeGap === 'outdated' ? m.netOutdated : m.netNoTextBefore;
  });
  protected readonly afterMissing = computed(() =>
    this.state().afterGap === 'outdated' ? this.m().netOutdated : this.m().netNoTextAfter,
  );
  /** Aucun texte des deux côtés pour la même raison : une seule phrase, sans colonnes. */
  protected readonly bothMissing = computed(() => {
    const { before, after, beforeGap, afterGap } = this.state();
    return before === null && after === null && beforeGap === afterGap;
  });
  protected readonly soleMissing = computed(() =>
    this.state().beforeGap === 'outdated' ? this.m().netOutdated : this.m().noFullText,
  );
}
