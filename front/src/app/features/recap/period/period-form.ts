import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  linkedSignal,
  output,
} from '@angular/core';
import type { PatchRef } from '../../../core/api/contract';
import { Formatter } from '../../../core/format/formatter';
import { injectMessages } from '../../../core/i18n/i18n';
import { CLOCK, todayUtc } from '../../../core/time/clock';
import { Button } from '../../../shared/ui/bouton/bouton';
import { RoleSelector, type SegmentOption } from '../../../shared/ui/selecteur-role/selecteur-role';
import { RECAP_I18N } from '../recap.i18n';
import {
  isValidPeriod,
  PERIOD_SHORTCUTS,
  type PeriodDraft,
  type PeriodError,
  type PeriodMode,
  type PeriodSelection,
  type PeriodShortcut,
  shortcutStart,
  toSelection,
  validatePeriod,
} from './period';

/** Période affichée à l'ouverture du formulaire. */
export interface PeriodInitial {
  readonly from: string | null;
  readonly fromVersion: string | null;
  readonly to: string | null;
}

const SHORTCUT_KEY: Readonly<
  Record<PeriodShortcut, 'shortcut1m' | 'shortcut3m' | 'shortcut6m' | 'shortcut1y' | 'shortcutAll'>
> = {
  '1m': 'shortcut1m',
  '3m': 'shortcut3m',
  '6m': 'shortcut6m',
  '1y': 'shortcut1y',
  all: 'shortcutAll',
};

let nextId = 0;

/**
 * Formulaire de période (spec front §2.1b) : début par date ou par version live, raccourcis, fin
 * facultative, mémorisation de la dernière partie (F8). Sert dans la feuille « Changer la
 * période » et en ligne au premier lancement.
 */
@Component({
  selector: 'app-period-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, RoleSelector],
  templateUrl: './period-form.html',
  styleUrls: ['../recap-forms.css', './period-form.css'],
})
export class PeriodForm {
  protected readonly m = injectMessages(RECAP_I18N);
  protected readonly format = inject(Formatter);
  protected readonly today = todayUtc(inject(CLOCK)());
  protected readonly ids = fieldIds(++nextId);
  protected readonly shortcuts = PERIOD_SHORTCUTS;
  protected readonly shortcutKey = SHORTCUT_KEY;

  readonly initial = input<PeriodInitial | null>(null);
  readonly lastPlayed = input<string | null>(null);
  /** Date du plancher de couverture, pour « Depuis le début ». */
  readonly floorDate = input<string | null>(null);
  /** Versions live, plus récentes d'abord ; null : liste indisponible. */
  readonly versions = input<readonly PatchRef[] | null>(null);
  readonly cancellable = input(false);

  readonly submitted = output<PeriodSelection>();
  readonly cancelled = output<void>();

  protected readonly mode = linkedSignal<PeriodMode>(() =>
    this.initial()?.fromVersion ? 'version' : 'date',
  );
  protected readonly fromDate = linkedSignal(() => this.initial()?.from ?? this.lastPlayed() ?? '');
  protected readonly fromVersion = linkedSignal(() => this.initial()?.fromVersion ?? '');
  protected readonly toDate = linkedSignal(() => this.initial()?.to ?? '');
  protected readonly remember = linkedSignal(() => this.mode() === 'date');

  protected readonly modeOptions = computed<readonly SegmentOption[]>(() => [
    { value: 'date', label: this.m().modeDate, tone: 'tous' },
    { value: 'version', label: this.m().modeVersion, tone: 'tous' },
  ]);

  private readonly draft = computed<PeriodDraft>(() => ({
    mode: this.mode(),
    fromDate: this.fromDate(),
    fromVersion: this.fromVersion(),
    toDate: this.toDate(),
  }));
  private readonly firstDate = computed(() => this.versions()?.at(-1)?.date ?? null);
  protected readonly errors = computed(() =>
    validatePeriod(this.draft(), this.today, this.firstDate()),
  );
  protected readonly valid = computed(() => isValidPeriod(this.errors()));
  /** « Indiquez une date » ne s'affiche pas sur un champ encore vide : le bouton reste inactif. */
  protected readonly fromErrorText = computed(() => this.errorText(this.errors().from, 'from'));
  protected readonly toErrorText = computed(() => this.errorText(this.errors().to, 'to'));

  protected readonly activeShortcut = computed(() =>
    this.mode() === 'date'
      ? (this.shortcuts.find(
          (shortcut) => shortcutStart(shortcut, this.today, this.floorDate()) === this.fromDate(),
        ) ?? null)
      : null,
  );
  protected readonly availableShortcuts = computed(() =>
    this.shortcuts.filter((shortcut) => shortcutStart(shortcut, this.today, this.floorDate())),
  );

  protected setMode(value: string): void {
    this.mode.set(value === 'version' ? 'version' : 'date');
  }

  protected applyShortcut(shortcut: PeriodShortcut): void {
    const start = shortcutStart(shortcut, this.today, this.floorDate());
    if (start !== null) {
      this.fromDate.set(start);
    }
  }

  protected useLastGame(date: string): void {
    this.mode.set('date');
    this.fromDate.set(date);
    this.toDate.set('');
    this.remember.set(true);
  }

  protected valueOf(event: Event): string {
    return (event.target as HTMLInputElement | HTMLSelectElement).value;
  }

  protected checkedOf(event: Event): boolean {
    return (event.target as HTMLInputElement).checked;
  }

  protected describedBy(help: string | null, error: string, hasError: boolean): string | null {
    const ids = [help, hasError ? error : null].filter((id) => id !== null);
    return ids.length === 0 ? null : ids.join(' ');
  }

  protected submit(event: Event): void {
    event.preventDefault();
    if (!this.valid()) {
      return;
    }
    this.submitted.emit(toSelection(this.draft(), this.remember()));
  }

  private errorText(error: PeriodError | null, field: 'from' | 'to'): string | null {
    const m = this.m();
    const draft = this.draft();
    const empty =
      field === 'to'
        ? draft.toDate === ''
        : draft.mode === 'version'
          ? draft.fromVersion === ''
          : draft.fromDate === '';
    switch (error) {
      case null:
        return null;
      case 'required':
        return empty
          ? null
          : draft.mode === 'version' && field === 'from'
            ? m.errorRequiredVersion
            : m.errorRequiredDate;
      case 'future':
        return m.errorFuture;
      case 'after-end':
        return m.errorAfterEnd;
      case 'before-first':
        return m.errorBeforeFirst(this.format.date(this.firstDate() ?? this.today));
    }
  }
}

function fieldIds(index: number) {
  const prefix = `app-periode-${index}`;
  return {
    from: `${prefix}-debut`,
    fromHelp: `${prefix}-debut-aide`,
    fromError: `${prefix}-debut-erreur`,
    version: `${prefix}-version`,
    versionHelp: `${prefix}-version-aide`,
    versionError: `${prefix}-version-erreur`,
    to: `${prefix}-fin`,
    toHelp: `${prefix}-fin-aide`,
    toError: `${prefix}-fin-erreur`,
    shortcuts: `${prefix}-raccourcis`,
  } as const;
}
