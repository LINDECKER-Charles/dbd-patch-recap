import { inject, Injectable } from '@angular/core';
import { I18nService } from '../i18n/i18n';
import {
  formatDateRange,
  formatMonthYear,
  formatNumber,
  formatShortDate,
  formatShortDateWithoutYear,
  formatTimestamp,
} from './format';

/**
 * Formats dans la langue courante. Lu depuis un gabarit, chaque appel suit le signal de langue :
 * un changement de langue redessine les vues OnPush concernées.
 */
@Injectable({ providedIn: 'root' })
export class Formatter {
  private readonly language = inject(I18nService).language;

  date(value: string): string {
    return formatShortDate(value, this.language());
  }

  dateWithoutYear(value: string): string {
    return formatShortDateWithoutYear(value, this.language());
  }

  range(from: string, to: string): { start: string; end: string } {
    return formatDateRange(from, to, this.language());
  }

  monthYear(value: string): string {
    return formatMonthYear(value, this.language());
  }

  timestamp(value: string): string {
    return formatTimestamp(value, this.language());
  }

  number(value: number): string {
    return formatNumber(value, this.language());
  }
}
