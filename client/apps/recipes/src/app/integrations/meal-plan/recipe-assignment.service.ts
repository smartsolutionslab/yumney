import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { createAsyncState, ERROR_MAPS, ROUTES } from '@yumney/shared/models';
import { MealPlanApiService, RecipeListItem } from '../../api';

const ASSIGN_TO_PATTERN = /^(\d{4})-W(\d{1,2})-(\w+)$/;

@Injectable()
export class RecipeAssignmentService {
  private mealPlanApi = inject(MealPlanApiService);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private destroyRef = inject(DestroyRef);
  private assignState = createAsyncState();

  readonly assignTo = signal<string | null>(null);
  readonly assignMode = computed(() => this.assignTo() !== null);
  readonly assigning = this.assignState.isLoading;
  readonly serverError = this.assignState.serverError;

  initFromRoute(): void {
    // The list stays on screen when only the query changes, e.g. via "Recipes" in the header.
    this.route.queryParamMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((params) => this.assignTo.set(params.get('assignTo')));
  }

  assign(recipe: RecipeListItem): void {
    const slot = this.parseSlot();
    if (!slot || this.assigning()) return;

    this.assignState.execute(
      this.mealPlanApi.assignRecipe(slot.year, slot.week, {
        day: slot.day,
        recipeIdentifier: recipe.identifier,
        recipeTitle: recipe.title,
      }),
      ERROR_MAPS.mealPlanner.assign,
      () => this.returnToPlanner(),
    );
  }

  cancel(): void {
    this.returnToPlanner();
  }

  private returnToPlanner(): void {
    const slot = this.parseSlot();
    void this.router.navigate([ROUTES.mealPlanner], slot ? { queryParams: { year: slot.year, week: slot.week } } : undefined);
  }

  private parseSlot(): { year: number; week: number; day: string } | null {
    const match = this.assignTo()?.match(ASSIGN_TO_PATTERN);
    if (!match) return null;
    const [, year, week, day] = match;
    return { year: Number(year), week: Number(week), day };
  }
}
