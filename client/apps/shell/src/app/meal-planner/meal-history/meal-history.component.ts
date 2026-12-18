import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import type { HttpErrorResponse } from '@angular/common/http';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { TranslocoModule } from '@jsverse/transloco';
import { debounceTime, distinctUntilChanged } from 'rxjs/operators';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { MealPlanApiService, type MealHistoryEntry } from '@yumney/shared/api-meal-plan';
import { ERROR_MAPS, mapHttpError } from '@yumney/shared/models';
import { AsyncStateComponent, IconComponent } from '@yumney/ui';

const SEARCH_DEBOUNCE_MS = 250;
const RESULTS_PAGE_SIZE = 50;

@Component({
  selector: 'yn-meal-history',
  standalone: true,
  imports: [TranslocoModule, ReactiveFormsModule, RouterLink, IconComponent, AsyncStateComponent],
  templateUrl: './meal-history.component.html',
  styleUrl: './meal-history.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MealHistoryComponent {
  private api = inject(MealPlanApiService);
  private router = inject(Router);

  protected term = new FormControl<string>('', { nonNullable: true });
  private searchTerm = toSignal(this.term.valueChanges.pipe(debounceTime(SEARCH_DEBOUNCE_MS), distinctUntilChanged()), {
    initialValue: '',
  });
  private search = rxResource({
    params: () => ({ term: this.searchTerm().trim() }),
    stream: ({ params }) => this.api.searchHistory({ term: params.term.length > 0 ? params.term : undefined, pageSize: RESULTS_PAGE_SIZE }),
  });

  protected results = computed<MealHistoryEntry[]>(() => (this.search.hasValue() ? this.search.value().items : []));
  protected loading = this.search.isLoading;
  protected error = computed(() => {
    const error = this.search.error();
    return error ? mapHttpError(error as HttpErrorResponse, ERROR_MAPS.mealPlanner.searchHistory) : null;
  });
  protected hasResults = computed(() => this.results().length > 0);

  protected onSelect(entry: MealHistoryEntry): void {
    const parsed = parseIsoWeek(entry.week);
    if (!parsed) return;
    void this.router.navigate(['/meal-planner'], {
      queryParams: { year: parsed.year, week: parsed.week },
    });
  }

  protected onClear(): void {
    this.term.setValue('');
  }

  protected onRetry(): void {
    this.search.reload();
  }
}

function parseIsoWeek(value: string): { year: number; week: number } | null {
  const match = /^(\d{4})-W(\d{2})$/.exec(value);
  if (!match) return null;
  const year = Number(match[1]);
  const week = Number(match[2]);
  if (!Number.isInteger(year) || !Number.isInteger(week)) return null;
  return { year, week };
}
