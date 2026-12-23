import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { finalize, forkJoin, Observable, Subscription } from 'rxjs';
import { createAsyncState, ERROR_MAPS, UI } from '@yumney/shared/models';
import { GetRecipesParams, RecipeApiService, RecipeListItem } from '../api';
import { RecipeChatSearchService } from '../integrations/chat/recipe-chat-search.service';

export interface ChatSearchOptions {
  pageSize: number;
  sortBy: 'Name' | 'Date' | 'Rating';
  sortDirection: 'Ascending' | 'Descending';
}

// The API's upper limit.
const MAX_PAGE_SIZE = 100;

export interface LoadedRecipes {
  recipes: RecipeListItem[];
  totalCount: number;
  currentPage: number;
  availableTags: string[];
  isAiPowered: boolean;
}

@Injectable()
export class RecipeListLoaderService {
  private recipeApi = inject(RecipeApiService);
  private chatSearch = inject(RecipeChatSearchService);
  private destroyRef = inject(DestroyRef);
  private asyncState = createAsyncState();
  private currentRequest?: Subscription;
  private refreshRequest?: Subscription;
  private isAppending = signal(false);

  /** Pages restored from memory are being compared with the server. */
  readonly isUpdating = signal(false);

  readonly recipes = signal<RecipeListItem[]>([]);
  readonly totalCount = signal(0);
  readonly currentPage = signal(1);
  readonly availableTags = signal<string[]>([]);
  readonly isAiPowered = signal(false);
  readonly isLoading = this.asyncState.isLoading;
  readonly serverError = this.asyncState.serverError;

  /** The recipes on screen belong to the previous search and are about to be replaced. */
  readonly isRefreshing = computed(() => this.isLoading() && !this.isAppending() && this.recipes().length > 0);

  /** Loads the first page. The previous recipes stay until the new ones arrive. */
  load(params: GetRecipesParams): void {
    this.isAiPowered.set(false);
    this.replaceRecipes(this.recipeApi.getRecipes({ ...params, page: 1 }), ({ items, totalCount }) => this.show(items, totalCount));
  }

  loadFromChat(query: string, options: ChatSearchOptions): void {
    this.isAiPowered.set(true);
    this.replaceRecipes(this.chatSearch.search(query, options), ({ items, fellBack }) => {
      if (fellBack) this.isAiPowered.set(false);
      this.show(items, items.length);
    });
  }

  /** Shows a list loaded earlier without asking the server. */
  restore(list: LoadedRecipes): void {
    this.recipes.set(list.recipes);
    this.totalCount.set(list.totalCount);
    this.currentPage.set(list.currentPage);
    this.availableTags.set(list.availableTags);
    this.isAiPowered.set(list.isAiPowered);
  }

  /** Brings the loaded pages up to date in the background. The list stays as it is if that fails. */
  refresh(params: GetRecipesParams): void {
    const wanted = this.currentPage() * (params.pageSize ?? UI.DEFAULT_PAGE_SIZE);
    const pageSize = Math.min(wanted, MAX_PAGE_SIZE);
    const requests = Array.from({ length: Math.ceil(wanted / pageSize) }, (_, index) =>
      this.recipeApi.getRecipes({ ...params, page: index + 1, pageSize }),
    );
    this.isUpdating.set(true);
    this.refreshRequest = forkJoin(requests)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.isUpdating.set(false)),
      )
      .subscribe({
        next: (responses) => {
          const items = responses.flatMap((response) => response.items).slice(0, wanted);
          this.recipes.set(items);
          this.totalCount.set(responses[0].totalCount);
          this.collectAvailableTags(items);
        },
        error: () => undefined,
      });
  }

  /** Keeps a change the user just made from being overwritten by an older answer. */
  cancelRefresh(): void {
    this.refreshRequest?.unsubscribe();
  }

  loadNextPage(params: GetRecipesParams): void {
    const page = this.currentPage() + 1;
    this.currentRequest?.unsubscribe();
    this.isAppending.set(true);
    this.currentRequest = this.asyncState.execute(this.recipeApi.getRecipes({ ...params, page }), ERROR_MAPS.recipes.list, (response) => {
      this.currentPage.set(page);
      this.totalCount.set(response.totalCount);
      this.recipes.update((existing) => [...existing, ...response.items]);
      this.collectAvailableTags(response.items);
    });
  }

  private replaceRecipes<T>(request: Observable<T>, onSuccess: (response: T) => void): void {
    this.currentRequest?.unsubscribe();
    this.cancelRefresh();
    this.isAppending.set(false);
    this.serverError.set(null);
    this.currentRequest = this.asyncState.execute(request, ERROR_MAPS.recipes.list, onSuccess, (error) => {
      this.show([], 0);
      this.serverError.set(error);
    });
  }

  private show(items: RecipeListItem[], totalCount: number): void {
    this.currentPage.set(1);
    this.recipes.set(items);
    this.totalCount.set(totalCount);
    this.collectAvailableTags(items);
  }

  private collectAvailableTags(items: RecipeListItem[]): void {
    const existing = new Set(this.availableTags());
    for (const item of items) {
      if (Array.isArray(item.tags)) {
        for (const tag of item.tags) existing.add(tag);
      }
    }
    this.availableTags.set([...existing].sort((a, b) => a.localeCompare(b)));
  }
}
