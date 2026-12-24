import { ChangeDetectionStrategy, Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { TranslocoModule } from '@jsverse/transloco';
import { createAsyncState, ERROR_MAPS, resourceError } from '@yumney/shared/models';
import { ActivityTimelineComponent, AsyncStateComponent, type ActivityEntry } from '@yumney/ui';
import { ActivityApiService, type ActivityTypeKey, type UserActivityItem } from '../api';

const FILTER_OPTIONS: ReadonlyArray<{ value: ActivityTypeKey | 'all'; labelKey: string }> = [
  { value: 'all', labelKey: 'account.activity.filter.all' },
  { value: 'recipe_imported', labelKey: 'account.activity.filter.imported' },
  { value: 'recipe_viewed', labelKey: 'account.activity.filter.viewed' },
  { value: 'recipe_cooked', labelKey: 'account.activity.filter.cooked' },
  { value: 'recipe_edited', labelKey: 'account.activity.filter.edited' },
  { value: 'recipe_deleted', labelKey: 'account.activity.filter.deleted' },
];

const PAGE_SIZE = 20;

@Component({
  selector: 'yn-activity-page',
  imports: [TranslocoModule, AsyncStateComponent, ActivityTimelineComponent],
  templateUrl: './activity.component.html',
  styleUrl: './activity.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ActivityComponent {
  protected readonly filterOptions = FILTER_OPTIONS;

  private api = inject(ActivityApiService);
  private moreState = createAsyncState();

  protected activeFilter = signal<ActivityTypeKey | 'all'>('all');

  // Changing the filter cancels the request still in flight, so a slow answer
  // for the previous filter never overwrites the current list.
  private firstPage = rxResource({
    params: () => ({ type: this.activeFilter() }),
    stream: ({ params }) => this.api.getActivity(activityQuery(params.type)),
  });

  protected entries = linkedSignal<UserActivityItem[]>(() => (this.firstPage.hasValue() ? this.firstPage.value().items : []));
  protected nextCursor = linkedSignal<string | null>(() => (this.firstPage.hasValue() ? this.firstPage.value().nextCursor : null));
  protected loading = computed(() => this.firstPage.isLoading() || this.moreState.isLoading());
  private firstPageError = resourceError(this.firstPage, ERROR_MAPS.account.load);
  protected error = computed(() => this.firstPageError() ?? this.moreState.serverError());
  protected hasMore = computed(() => this.nextCursor() !== null);

  protected timelineEntries = computed<ActivityEntry[]>(() =>
    this.entries().map((entry) => ({
      type: entry.type,
      recipeIdentifier: entry.recipeIdentifier,
      recipeTitle: entry.recipeTitle,
      occurredAt: entry.occurredAt,
    })),
  );

  protected onFilterChange(value: ActivityTypeKey | 'all'): void {
    if (this.activeFilter() === value) return;
    this.activeFilter.set(value);
  }

  protected onRetry(): void {
    this.firstPage.reload();
  }

  protected onLoadMore(): void {
    const cursor = this.nextCursor();
    if (cursor === null) return;

    const type = this.activeFilter();
    this.moreState.execute(this.api.getActivity({ ...activityQuery(type), cursor }), ERROR_MAPS.account.load, (page) => {
      // A filter change while this page was loading has already replaced the list.
      if (this.activeFilter() !== type) return;
      this.entries.update((current) => [...current, ...page.items]);
      this.nextCursor.set(page.nextCursor);
    });
  }
}

function activityQuery(type: ActivityTypeKey | 'all'): { limit: number; type?: ActivityTypeKey } {
  return type === 'all' ? { limit: PAGE_SIZE } : { limit: PAGE_SIZE, type };
}
