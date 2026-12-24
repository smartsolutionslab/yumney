import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { TranslocoModule } from '@jsverse/transloco';
import { MealPlanApiService, type MealAnalytics } from '@yumney/shared/api-meal-plan';
import { ERROR_MAPS, resourceError } from '@yumney/shared/models';
import { AsyncStateComponent, IconComponent } from '@yumney/ui';

type ViewMode = 'month' | 'year';

const MONTHS = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12] as const;

const DONUT_RADIUS = 56;
const DONUT_CIRCUMFERENCE = 2 * Math.PI * DONUT_RADIUS;

@Component({
  selector: 'yn-meal-analytics',
  imports: [TranslocoModule, IconComponent, RouterLink, AsyncStateComponent],
  templateUrl: './meal-analytics.component.html',
  styleUrl: './meal-analytics.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MealAnalyticsComponent {
  private api = inject(MealPlanApiService);

  protected viewMode = signal<ViewMode>('month');
  protected year = signal(new Date().getFullYear());
  protected month = signal(new Date().getMonth() + 1);

  // Switching the period cancels the request still in flight, so a slow answer
  // for an earlier period never overwrites the one on screen.
  private analyticsResource = rxResource({
    params: () => ({ year: this.year(), month: this.viewMode() === 'month' ? this.month() : undefined }),
    stream: ({ params }) => this.api.getMealAnalytics(params.year, params.month),
  });

  protected analytics = computed<MealAnalytics | null>(() => (this.analyticsResource.hasValue() ? this.analyticsResource.value() : null));
  protected loading = this.analyticsResource.isLoading;
  protected error = resourceError(this.analyticsResource, ERROR_MAPS.mealPlanner.analytics);

  protected months = MONTHS;

  protected periodLabel = computed(() => {
    if (this.viewMode() === 'year') return String(this.year());
    return `${this.year()}-${String(this.month()).padStart(2, '0')}`;
  });

  protected donutSegments = computed(() => {
    const distribution = this.analytics()?.categoryDistribution ?? [];
    let offset = 0;
    return distribution.map((share) => {
      const length = (share.percentage / 100) * DONUT_CIRCUMFERENCE;
      const segment = {
        category: share.category,
        count: share.count,
        percentage: share.percentage,
        dashArray: `${length} ${DONUT_CIRCUMFERENCE - length}`,
        dashOffset: -offset,
      };
      offset += length;
      return segment;
    });
  });

  protected circumference = DONUT_CIRCUMFERENCE;
  protected donutRadius = DONUT_RADIUS;

  protected onSetView(mode: ViewMode): void {
    this.viewMode.set(mode);
  }

  protected onPreviousPeriod(): void {
    if (this.viewMode() === 'year') {
      this.year.update((year) => year - 1);
    } else if (this.month() <= 1) {
      this.year.update((year) => year - 1);
      this.month.set(12);
    } else {
      this.month.update((value) => value - 1);
    }
  }

  protected onNextPeriod(): void {
    if (this.viewMode() === 'year') {
      this.year.update((year) => year + 1);
    } else if (this.month() >= 12) {
      this.year.update((year) => year + 1);
      this.month.set(1);
    } else {
      this.month.update((value) => value + 1);
    }
  }

  protected onRetry(): void {
    this.analyticsResource.reload();
  }
}
