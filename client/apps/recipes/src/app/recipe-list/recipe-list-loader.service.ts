import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, Subscription } from 'rxjs';
import { createAsyncState, ERROR_MAPS } from '@yumney/shared/models';
import { GetRecipesParams, RecipeApiService, RecipeListItem } from '../api';
import { RecipeChatSearchService } from '../integrations/chat/recipe-chat-search.service';

export interface ChatSearchOptions {
  pageSize: number;
  sortBy: 'Name' | 'Date' | 'Rating';
  sortDirection: 'Ascending' | 'Descending';
}

@Injectable()
export class RecipeListLoaderService {
  private recipeApi = inject(RecipeApiService);
  private chatSearch = inject(RecipeChatSearchService);
  private asyncState = createAsyncState();
  private currentRequest?: Subscription;
  private isAppending = signal(false);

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
