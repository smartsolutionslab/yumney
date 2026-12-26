import { Component, ChangeDetectionStrategy, DestroyRef, ElementRef, effect, inject, linkedSignal, signal, computed } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { TranslocoModule } from '@jsverse/transloco';
import { MealPlanApiService, type WeeklyPlan, type MealSlot, type GenerateShoppingListResult } from '@yumney/shared/api-meal-plan';
import { createRestartableTimeout, injectAsyncStates, ERROR_MAPS, resourceError, UI } from '@yumney/shared/models';
import { AsyncStateComponent, IconComponent } from '@yumney/ui';
import { MealSuggestionPanelComponent } from './meal-suggestion-panel/meal-suggestion-panel.component';
import { attachHorizontalSwipe } from './attach-horizontal-swipe';
import { DAY_NAMES, isoWeekOf, isToday, weeksInIsoYear } from './meal-planner-dates';

@Component({
  selector: 'yn-meal-planner',
  imports: [TranslocoModule, IconComponent, AsyncStateComponent, MealSuggestionPanelComponent],
  templateUrl: './meal-planner.component.html',
  styleUrl: './meal-planner.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MealPlannerComponent {
  private api = inject(MealPlanApiService);
  private router = inject(Router);
  private route = inject(ActivatedRoute);
  private host = inject(ElementRef<HTMLElement>);
  private destroyRef = inject(DestroyRef);
  private states = injectAsyncStates('generate', 'clearSlot', 'copy');

  private currentWeek = isoWeekOf();

  protected year = signal(this.currentWeek.year);
  protected weekNumber = signal(this.currentWeek.week);

  // Swiping through weeks cancels the request still in flight, so a slow answer
  // for an earlier week never overwrites the one on screen.
  private planResource = rxResource({
    params: () => ({ year: this.year(), week: this.weekNumber() }),
    stream: ({ params }) => this.api.getWeeklyPlan(params.year, params.week),
  });
  private loadError = resourceError(this.planResource, ERROR_MAPS.mealPlanner.load);

  protected plan = computed<WeeklyPlan | null>(() => (this.planResource.hasValue() ? this.planResource.value() : null));
  protected loading = this.planResource.isLoading;
  protected error = computed(
    () => this.loadError() ?? this.states.generate.serverError() ?? this.states.clearSlot.serverError() ?? this.states.copy.serverError(),
  );
  protected generatingList = this.states.generate.isLoading;
  protected copyingToCurrent = this.states.copy.isLoading;

  protected weekLabel = computed(() => `${this.year()}-W${String(this.weekNumber()).padStart(2, '0')}`);

  // Belongs to one week, so it disappears when another one is opened.
  protected shoppingResult = linkedSignal<string, GenerateShoppingListResult | null>({ source: this.weekLabel, computation: () => null });
  private hideShoppingResult = createRestartableTimeout(UI.RESULT_DISPLAY_MS, () => this.shoppingResult.set(null));

  protected isPastWeek = computed(() => {
    const { year, week } = this.currentWeek;
    return this.year() < year || (this.year() === year && this.weekNumber() < week);
  });

  protected days = DAY_NAMES;

  protected dinnerSlots = computed(() => {
    const plan = this.plan();
    if (!plan) return this.days.map((day) => ({ day, slot: null as MealSlot | null }));
    return this.days.map((day) => ({
      day,
      slot: plan.slots.find((slot) => slot.day === day && slot.mealType === 'Dinner') ?? null,
    }));
  });

  constructor() {
    const queryParams = this.route.snapshot.queryParamMap;
    const yearParam = Number(queryParams.get('year'));
    const weekParam = Number(queryParams.get('week'));
    if (Number.isInteger(yearParam) && yearParam > 0) this.year.set(yearParam);
    if (Number.isInteger(weekParam) && weekParam > 0 && weekParam <= weeksInIsoYear(this.year())) {
      this.weekNumber.set(weekParam);
    }
    effect(() => {
      if (this.planResource.status() === 'resolved') queueMicrotask(() => this.scrollTodayIntoView());
    });
    attachHorizontalSwipe(this.host.nativeElement, this.destroyRef, {
      onSwipeLeft: () => this.onNextWeek(),
      onSwipeRight: () => this.onPreviousWeek(),
    });
  }

  protected onOpenHistory(): void {
    void this.router.navigate(['/meal-planner/history']);
  }

  protected onOpenAnalytics(): void {
    void this.router.navigate(['/meal-planner/analytics']);
  }

  protected onPreviousWeek(): void {
    if (this.weekNumber() <= 1) {
      this.year.update((year) => year - 1);
      this.weekNumber.set(weeksInIsoYear(this.year()));
    } else {
      this.weekNumber.update((week) => week - 1);
    }
  }

  protected onNextWeek(): void {
    if (this.weekNumber() >= weeksInIsoYear(this.year())) {
      this.year.update((year) => year + 1);
      this.weekNumber.set(1);
    } else {
      this.weekNumber.update((week) => week + 1);
    }
  }

  protected hasRecipeSlots = computed(() => this.plan()?.slots.some((slot) => slot.contentType === 'Recipe') ?? false);

  protected canSuggest = computed(() => this.plan() !== null && !this.isPastWeek() && !this.hasRecipeSlots());

  protected onSuggestionAccepted(): void {
    this.planResource.reload();
  }

  protected onGenerateShoppingList(): void {
    this.shoppingResult.set(null);
    const week = this.weekLabel();

    this.states.generate.execute(
      this.api.generateShoppingList(this.year(), this.weekNumber()),
      ERROR_MAPS.mealPlanner.generateShoppingList,
      (result) => {
        if (this.weekLabel() !== week) return;
        this.shoppingResult.set(result);
        this.hideShoppingResult.start();
      },
    );
  }

  protected onSelectSlot(day: string): void {
    if (this.isPastWeek()) return;
    void this.router.navigate(['/recipes'], {
      queryParams: {
        assignTo: `${this.weekLabel()}-${day}`,
      },
    });
  }

  protected onClearSlot(day: string): void {
    if (this.isPastWeek()) return;
    const week = this.weekLabel();
    this.states.clearSlot.execute(this.api.clearSlot(this.year(), this.weekNumber(), { day }), ERROR_MAPS.mealPlanner.clearSlot, (plan) => {
      // The user may have swiped on; the answer must not replace the week now on screen.
      if (this.weekLabel() === week) this.planResource.set(plan);
    });
  }

  protected onCopyToCurrentWeek(): void {
    if (!this.isPastWeek()) return;
    const srcYear = this.year();
    const srcWeek = this.weekNumber();
    this.states.copy.execute(
      this.api.copyPlanToWeek(srcYear, srcWeek, this.currentWeek.year, this.currentWeek.week),
      ERROR_MAPS.mealPlanner.copyToWeek,
      () => {
        this.year.set(this.currentWeek.year);
        this.weekNumber.set(this.currentWeek.week);
        // Needed when the user has already swiped to the current week; otherwise the week change loads it.
        this.planResource.reload();
      },
    );
  }

  private scrollTodayIntoView(): void {
    const host = this.host.nativeElement as HTMLElement;
    const el = host.querySelector('.day-card.today') as HTMLElement | null;
    el?.scrollIntoView({ block: 'nearest', behavior: 'smooth' });
  }

  protected onRetry(): void {
    this.planResource.reload();
  }

  protected isToday(dayName: string): boolean {
    const { year, week } = this.currentWeek;
    return this.year() === year && this.weekNumber() === week && isToday(dayName);
  }
}
