import {
  ChangeDetectionStrategy,
  Component,
  computed,
  type ElementRef,
  input,
  model,
  type OnDestroy,
  output,
  viewChild,
} from '@angular/core';
import { COMMON_I18N } from '../../../core/i18n/common.i18n';
import { injectMessages } from '../../../core/i18n/i18n';

/** Anti-rebond de la saisie (charte). */
export const SEARCH_DEBOUNCE_MS = 250;

let nextId = 0;

/**
 * ChampRecherche de la charte (UC4). Libellé visible au-dessus, jamais remplacé par le
 * placeholder ; `termChange` part 250 ms après la dernière frappe (ou tout de suite sur Entrée). Le
 * bouton natif d'effacement est remplacé par un bouton de 44 px « Effacer la recherche ».
 */
@Component({
  selector: 'app-champ-recherche',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'app-contents' },
  templateUrl: './champ-recherche.html',
})
export class SearchField implements OnDestroy {
  protected readonly m = injectMessages(COMMON_I18N);
  protected readonly inputId = `app-recherche-${++nextId}`;
  protected readonly helpId = `${this.inputId}-aide`;
  private readonly field = viewChild.required<ElementRef<HTMLInputElement>>('field');
  private timer: ReturnType<typeof setTimeout> | null = null;

  readonly value = model('');
  readonly label = input<string | null>(null);
  readonly placeholder = input<string | null>(null);
  readonly help = input<string | null>(null);

  /** Terme saisi, nettoyé des espaces de bord, après anti-rebond. */
  readonly termChange = output<string>();

  protected readonly resolvedLabel = computed(() => this.label() ?? this.m().searchLabel);
  protected readonly resolvedPlaceholder = computed(
    () => this.placeholder() ?? this.m().searchPlaceholder,
  );
  protected readonly resolvedHelp = computed(() => this.help() ?? this.m().searchHelp);

  protected onInput(event: Event): void {
    this.value.set((event.target as HTMLInputElement).value);
    this.schedule();
  }

  protected submit(event: Event): void {
    event.preventDefault();
    this.flush();
  }

  protected clear(): void {
    this.value.set('');
    this.flush();
    this.field().nativeElement.focus();
  }

  ngOnDestroy(): void {
    this.cancel();
  }

  private schedule(): void {
    this.cancel();
    this.timer = setTimeout(() => this.flush(), SEARCH_DEBOUNCE_MS);
  }

  private flush(): void {
    this.cancel();
    this.termChange.emit(this.value().trim());
  }

  private cancel(): void {
    if (this.timer !== null) {
      clearTimeout(this.timer);
      this.timer = null;
    }
  }
}
