import { InjectionToken } from '@angular/core';

/** Horloge injectable : les tests figent le temps sans toucher aux minuteurs globaux. */
export const CLOCK = new InjectionToken<() => Date>('CLOCK', {
  providedIn: 'root',
  factory: () => () => new Date(),
});

/** Date civile UTC du jour, `YYYY-MM-DD`. */
export function todayUtc(now: Date): string {
  return now.toISOString().slice(0, 10);
}
