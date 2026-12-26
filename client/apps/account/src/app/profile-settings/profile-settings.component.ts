import { ChangeDetectionStrategy, Component, computed, effect, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoModule } from '@jsverse/transloco';
import { shareReplay, tap } from 'rxjs';
import {
  createAsyncState,
  createRestartableTimeout,
  debouncedEffect,
  ERROR_MAPS,
  LanguageService,
  ThemeService,
  UI,
  UserPreferencesService,
  VoiceService,
} from '@yumney/shared/models';
import { AsyncStateComponent, SettingsCardComponent } from '@yumney/ui';
import { UserProfileApiService, type UpdateProfileRequest, type UserProfile } from '../api';

const AUTOSAVE_DEBOUNCE_MS = 400;

@Component({
  selector: 'yn-profile-settings',
  imports: [FormsModule, TranslocoModule, AsyncStateComponent, SettingsCardComponent],
  templateUrl: './profile-settings.component.html',
  styleUrl: './profile-settings.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProfileSettingsComponent {
  private api = inject(UserProfileApiService);
  private theme = inject(ThemeService);
  private voice = inject(VoiceService);
  private preferences = inject(UserPreferencesService);
  private language = inject(LanguageService);
  private loadState = createAsyncState();
  private saveState = createAsyncState();
  private autosaveTick = signal(0);

  protected profile = signal<UserProfile | null>(null);
  protected loading = this.loadState.isLoading;
  protected saving = this.saveState.isLoading;
  protected error = computed(() => this.loadState.serverError() ?? this.saveState.serverError());
  protected saved = signal(false);
  private hideSaved = createRestartableTimeout(UI.SAVED_INDICATOR_MS, () => this.saved.set(false));

  // Identity
  protected displayName = signal('');
  protected email = signal('');

  // Language & units
  protected preferredLanguage = signal<'en' | 'de'>('en');
  protected preferredUnitSystem = signal<'metric' | 'imperial'>('metric');

  // Appearance
  protected themeChoice = signal<'light' | 'dark' | 'system'>('system');

  // Cooking
  protected defaultServings = signal(4);
  protected dietaryType = signal<string>('');
  protected restrictions = signal<string[]>([]);
  protected minVeggieMeals = signal<number | null>(null);
  protected maxRedMeatMeals = signal<number | null>(null);
  protected cookingEffort = signal<string>('');

  // Voice
  protected voiceEnabled = signal(true);
  protected voiceSpeed = signal<'slow' | 'normal' | 'fast'>('normal');
  protected voiceAutoRead = signal(false);

  // Notifications
  protected timerHaptic = signal(true);
  protected timerSound = signal(true);

  protected readonly languages: Array<'en' | 'de'> = ['en', 'de'];
  protected readonly unitSystems: Array<'metric' | 'imperial'> = ['metric', 'imperial'];
  protected readonly themes: Array<'light' | 'dark' | 'system'> = ['light', 'dark', 'system'];
  protected readonly voiceSpeeds: Array<'slow' | 'normal' | 'fast'> = ['slow', 'normal', 'fast'];
  protected readonly dietaryTypes = ['omnivore', 'vegetarian', 'vegan', 'pescatarian', 'flexitarian'];
  protected readonly availableRestrictions = [
    'gluten-free',
    'lactose-free',
    'nut-allergy',
    'egg-free',
    'soy-free',
    'shellfish-allergy',
    'halal',
    'kosher',
  ];
  protected readonly cookingEfforts = ['quick-weekdays', 'balanced', 'elaborate-weekends'];

  constructor() {
    debouncedEffect(this.autosaveTick, AUTOSAVE_DEBOUNCE_MS, () => this.persist(), { flushOnDestroy: true });

    effect(() => {
      // Push theme + voice settings into local services so the change is
      // visible immediately, even before the server round-trip resolves.
      // Before the profile loads the fields hold form defaults, which must
      // not overwrite the user's stored choice.
      if (this.profile() === null) return;
      this.theme.setTheme(this.themeChoice());
      this.voice.setMuted(!this.voiceEnabled());
      this.voice.setLanguage(this.preferredLanguage());
    });

    effect(() => {
      // Wait for the profile: before it loads, preferredLanguage holds the
      // form default, and switching to it would overwrite the stored choice.
      const lang = this.preferredLanguage();
      if (this.profile() !== null && this.language.activeLang !== lang) {
        this.language.switchTo(lang);
      }
    });

    this.loadProfile();
  }

  protected onChange(): void {
    this.saved.set(false);
    this.autosaveTick.update((tick) => tick + 1);
  }

  protected onToggleRestriction(restriction: string): void {
    const current = this.restrictions();
    const next = current.includes(restriction) ? current.filter((entry) => entry !== restriction) : [...current, restriction];
    this.restrictions.set(next);
    this.onChange();
  }

  protected onRetry(): void {
    this.loadProfile();
  }

  private persist(): void {
    if (this.profile() === null) return;

    const request: UpdateProfileRequest = {
      displayName: this.displayName().trim() || null,
      preferredLanguage: this.preferredLanguage(),
      preferredUnitSystem: this.preferredUnitSystem(),
      defaultServings: this.defaultServings(),
      theme: this.themeChoice(),
      voiceSettings: {
        enabled: this.voiceEnabled(),
        speed: this.voiceSpeed(),
        autoReadInCookMode: this.voiceAutoRead(),
      },
      notificationPreferences: {
        timerHapticFeedback: this.timerHaptic(),
        timerSoundAlerts: this.timerSound(),
      },
      dietaryType: this.dietaryType() || null,
      restrictions: this.restrictions(),
      minVeggieMeals: this.minVeggieMeals(),
      maxRedMeatMeals: this.maxRedMeatMeals(),
      cookingEffort: this.cookingEffort() || null,
    };

    // Subscribed separately from the page, so leaving it does not cancel the save.
    const save = this.api.updateProfile(request).pipe(
      tap((updated) => this.preferences.applyProfile(updated)),
      shareReplay(1),
    );
    save.subscribe({ error: () => undefined });

    this.saveState.execute(save, ERROR_MAPS.account.save, (updated) => {
      this.profile.set(updated);
      this.saved.set(true);
      this.hideSaved.start();
    });
  }

  private loadProfile(): void {
    this.loadState.execute(this.api.getProfile(), ERROR_MAPS.account.load, (profile) => {
      this.profile.set(profile);
      this.preferences.applyProfile(profile);
      this.displayName.set(profile.displayName);
      this.email.set(profile.email);
      this.preferredLanguage.set((profile.preferredLanguage === 'de' ? 'de' : 'en') as 'en' | 'de');
      this.preferredUnitSystem.set((profile.preferredUnitSystem === 'imperial' ? 'imperial' : 'metric') as 'metric' | 'imperial');
      this.themeChoice.set(profile.theme);
      this.defaultServings.set(profile.defaultServings);
      this.dietaryType.set(profile.dietaryProfile.dietaryType ?? '');
      this.restrictions.set([...profile.dietaryProfile.restrictions]);
      this.minVeggieMeals.set(profile.dietaryProfile.minVeggieMeals);
      this.maxRedMeatMeals.set(profile.dietaryProfile.maxRedMeatMeals);
      this.cookingEffort.set(profile.dietaryProfile.cookingEffort ?? '');
      this.voiceEnabled.set(profile.voiceSettings.enabled);
      this.voiceSpeed.set(profile.voiceSettings.speed);
      this.voiceAutoRead.set(profile.voiceSettings.autoReadInCookMode);
      this.timerHaptic.set(profile.notificationPreferences.timerHapticFeedback);
      this.timerSound.set(profile.notificationPreferences.timerSoundAlerts);
    });
  }
}
