import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { IonContent, IonModal } from '@ionic/angular';
import { finalize } from 'rxjs';
import type { Meta } from '../../core/api/contract';
import { MetaService } from '../../core/data/meta-service';
import { isCivilDate } from '../../core/format/format';
import { Formatter } from '../../core/format/formatter';
import { COMMON_I18N } from '../../core/i18n/common.i18n';
import { I18nService, injectMessages } from '../../core/i18n/i18n';
import {
  type Language,
  LANGUAGES,
  Preferences,
  type RoleFilter,
} from '../../core/preferences/preferences';
import { OfflineCache } from '../../core/storage/offline-cache';
import { CLOCK, todayUtc } from '../../core/time/clock';
import { PageBar } from '../../shared/layout/barre/barre';
import { Button } from '../../shared/ui/bouton/bouton';
import { Glyph } from '../../shared/ui/icone/icone';
import { RoleSelector, type SegmentOption } from '../../shared/ui/selecteur-role/selecteur-role';
import { RecentSearches } from '../recherche/recent-searches';
import { REGLAGES_I18N } from './reglages.i18n';

/**
 * Version de l'application. Recopiée plutôt qu'importée : un import de `package.json` embarque le
 * fichier entier dans le bundle. Le test de l'écran vérifie qu'elle suit `package.json`.
 */
export const APP_VERSION = '0.1.0';

/** Annonces Steam de Dead by Daylight : source de toutes les notes. */
export const STEAM_NEWS_URL = 'https://store.steampowered.com/news/app/381210';

// Noms des langues dans leur propre langue : ils ne se traduisent pas.
const LANGUAGE_OPTIONS: readonly SegmentOption[] = [
  { value: 'fr', label: 'Français', tone: 'tous', lang: 'fr' },
  { value: 'en', label: 'English', tone: 'tous', lang: 'en' },
];

/**
 * E7 — Réglages et à propos (`/reglages`), spec front §2.7. Toutes les préférences restent sur
 * l'appareil ; la mention légale n'est jamais masquable et ne dépend d'aucun chargement.
 */
@Component({
  selector: 'app-reglages-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [IonContent, IonModal, PageBar, Button, Glyph, RoleSelector],
  templateUrl: './reglages.page.html',
  styleUrl: './reglages.page.scss',
})
export class ReglagesPage {
  private readonly preferences = inject(Preferences);
  private readonly i18n = inject(I18nService);
  private readonly cache = inject(OfflineCache);
  private readonly recent = inject(RecentSearches);
  private readonly metaService = inject(MetaService);
  private readonly now = inject(CLOCK);
  protected readonly format = inject(Formatter);
  protected readonly m = injectMessages(REGLAGES_I18N);
  protected readonly common = injectMessages(COMMON_I18N);

  protected readonly languageOptions = LANGUAGE_OPTIONS;
  protected readonly appVersion = APP_VERSION;
  protected readonly steamNewsUrl = STEAM_NEWS_URL;
  /**
   * Borne de la dernière partie : le jour UTC, celui du formulaire de période et de la fin par
   * défaut de l'API. Un jour local plus avancé donnerait un récap `from > to` (invalid-interval).
   */
  protected readonly today = todayUtc(this.now());

  protected readonly language = this.i18n.language;
  protected readonly current = this.preferences.current;

  /** Horodatage du dernier enregistrement hors ligne ; undefined tant qu'il n'est pas lu. */
  protected readonly savedAt = signal<string | null | undefined>(undefined);
  protected readonly confirmOpen = signal(false);
  protected readonly cleared = signal(false);

  // Lu après la méta : son chargement écrit lui-même dans le cache.
  private readonly meta = rxResource({
    stream: () => this.metaService.load().pipe(finalize(() => void this.refreshSavedAt())),
  });

  protected readonly about = computed(() => {
    if (this.meta.status() === 'error') return { kind: 'unavailable' as const };
    if (!this.meta.hasValue()) return { kind: 'loading' as const };
    const loaded = this.meta.value();
    return loaded === undefined
      ? { kind: 'loading' as const }
      : { kind: 'ready' as const, meta: loaded.data, lines: this.aboutLines(loaded.data) };
  });

  protected setLanguage(value: string): void {
    if (LANGUAGES.includes(value as Language)) {
      this.i18n.setLanguage(value as Language);
    }
  }

  protected setRole(value: string): void {
    if (value === 'killer' || value === 'survivor' || value === 'both') {
      this.preferences.setPreferredRole(value satisfies RoleFilter);
    }
  }

  protected setLastPlayed(event: Event): void {
    const input = event.target as HTMLInputElement;
    if (isCivilDate(input.value) && input.value <= this.today) {
      this.preferences.setLastPlayed(input.value);
    } else {
      input.value = this.current().lastPlayed ?? '';
    }
  }

  protected forgetLastPlayed(): void {
    this.preferences.setLastPlayed(null);
  }

  protected setShowPtb(event: Event): void {
    this.preferences.setShowPtb((event.target as HTMLInputElement).checked);
  }

  protected requestClear(): void {
    this.cleared.set(false);
    this.confirmOpen.set(true);
  }

  protected cancelClear(): void {
    this.confirmOpen.set(false);
  }

  protected async confirmClear(): Promise<void> {
    this.confirmOpen.set(false);
    await this.cache.clear();
    this.recent.clear();
    this.savedAt.set(null);
    this.cleared.set(true);
  }

  private async refreshSavedAt(): Promise<void> {
    this.savedAt.set(await this.cache.lastSavedAt().catch(() => null));
  }

  private aboutLines(meta: Meta): string[] {
    const m = this.m();
    const lines = [m.apiVersion(meta.apiVersion)];
    const ingestion = meta.lastIngestion;
    if (ingestion === null) {
      lines.push(m.noIngestion);
    } else {
      const date = this.format.timestamp(ingestion.at);
      lines.push(ingestion.status === 'ok' ? m.dataUpdated(date) : m.dataUpdateFailed(date));
    }
    lines.push(
      m.coverageFloor(meta.coverage.floorVersion, this.format.date(meta.coverage.floorDate)),
    );
    if (meta.coverage.gaps.length > 0) {
      lines.push(m.coverageGaps(meta.coverage.gaps.join(', ')));
    }
    return lines;
  }
}
