import { Component, ChangeDetectionStrategy, computed, inject, OnDestroy, OnInit, signal } from '@angular/core';
import { TranslocoModule } from '@jsverse/transloco';
import { RecipeApiService, GetRecipesParams } from '../api';
import { debouncedEffect, ROUTES, UI, toggleFavoriteInList } from '@yumney/shared/models';
import { RouterLink } from '@angular/router';
import {
  ButtonComponent,
  EMPTY_FILTER,
  EmptyStateComponent,
  FilterPanelComponent,
  InfiniteScrollDirective,
  MessageBannerComponent,
  type RecipeFilterValue,
  StaggerNewItemsDirective,
  IconComponent,
} from '@yumney/ui';
import { RecipeCardComponent } from './recipe-card/recipe-card.component';
import { SortMenuComponent, SortMenuOption } from './sort-menu/sort-menu.component';
import { RecipeListLoaderService } from './recipe-list-loader.service';
import { RecipeListMemoryService } from './recipe-list-memory.service';
import { RecipeAssignmentService } from '../integrations/meal-plan/recipe-assignment.service';
import { MultiRecipePreviewDialogComponent } from '../integrations/shopping/multi-recipe-preview-dialog/multi-recipe-preview-dialog.component';
import { MultiRecipeShoppingListService } from '../integrations/shopping/multi-recipe-shopping-list.service';
import { RecipeChatSearchService } from '../integrations/chat/recipe-chat-search.service';

interface SortOption extends SortMenuOption {
  by: 'Name' | 'Date' | 'Rating';
  dir: 'Ascending' | 'Descending';
}

@Component({
  selector: 'yn-recipe-list',
  imports: [
    TranslocoModule,
    RouterLink,
    IconComponent,
    InfiniteScrollDirective,
    StaggerNewItemsDirective,
    ButtonComponent,
    EmptyStateComponent,
    FilterPanelComponent,
    MessageBannerComponent,
    RecipeCardComponent,
    SortMenuComponent,
    MultiRecipePreviewDialogComponent,
  ],
  providers: [RecipeAssignmentService, MultiRecipeShoppingListService, RecipeChatSearchService, RecipeListLoaderService],
  templateUrl: './recipe-list.component.html',
  styleUrl: './recipe-list.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RecipeListComponent implements OnInit, OnDestroy {
  protected readonly ROUTES = ROUTES;

  private static readonly sortOptionList: readonly SortOption[] = [
    { value: 'date-desc', by: 'Date', dir: 'Descending', labelKey: 'recipes.list.sort.dateDesc' },
    { value: 'date-asc', by: 'Date', dir: 'Ascending', labelKey: 'recipes.list.sort.dateAsc' },
    { value: 'name-asc', by: 'Name', dir: 'Ascending', labelKey: 'recipes.list.sort.nameAsc' },
    { value: 'name-desc', by: 'Name', dir: 'Descending', labelKey: 'recipes.list.sort.nameDesc' },
    { value: 'rating-desc', by: 'Rating', dir: 'Descending', labelKey: 'recipes.list.sort.ratingDesc' },
    { value: 'rating-asc', by: 'Rating', dir: 'Ascending', labelKey: 'recipes.list.sort.ratingAsc' },
  ];

  private recipeApi = inject(RecipeApiService);
  private chatSearch = inject(RecipeChatSearchService);
  private loader = inject(RecipeListLoaderService);
  private memory = inject(RecipeListMemoryService);
  private visit = this.memory.currentVisit();
  private searchInput = signal('');

  constructor() {
    debouncedEffect(this.searchInput, UI.SEARCH_DEBOUNCE_MS, (value) => {
      const search = value.trim();
      if (search === this.activeSearch()) return;
      this.activeSearch.set(search);
      this.reload();
    });
  }

  protected assignment = inject(RecipeAssignmentService);
  protected multiSelect = inject(MultiRecipeShoppingListService);

  recipes = this.loader.recipes;
  totalCount = this.loader.totalCount;
  currentPage = this.loader.currentPage;
  availableTags = this.loader.availableTags;
  isAiPowered = this.loader.isAiPowered;
  isLoading = this.loader.isLoading;
  isRefreshing = this.loader.isRefreshing;
  isUpdating = this.loader.isUpdating;
  pageSize = signal(UI.DEFAULT_PAGE_SIZE);
  sortBy = signal<'Name' | 'Date' | 'Rating'>('Date');
  sortDirection = signal<'Ascending' | 'Descending'>('Descending');
  serverError = computed(() => this.assignment.serverError() ?? this.multiSelect.serverError() ?? this.loader.serverError());
  searchQuery = signal('');
  activeSearch = signal('');
  filter = signal<RecipeFilterValue>({ ...EMPTY_FILTER });
  filterPanelOpen = signal(false);

  // Pagination + load-more disabled in AI mode: chat returns a small fixed
  // set (top-N suggestions), there's no concept of "next page" to ask for.
  hasMore = computed(() => !this.isAiPowered() && this.recipes().length < this.totalCount());

  currentSort = computed(() => {
    const by = this.sortBy().toLowerCase();
    const dir = this.sortDirection() === 'Ascending' ? 'asc' : 'desc';
    return `${by}-${dir}`;
  });

  readonly sortOptions = RecipeListComponent.sortOptionList;

  filterActiveCount = computed(() => {
    const filter = this.filter();
    let count = filter.tags.length;
    if (filter.difficulty !== null) count += 1;
    if (filter.maxPrepTime !== null) count += 1;
    if (filter.maxCookTime !== null) count += 1;
    if (filter.favoritesOnly) count += 1;
    return count;
  });

  ngOnInit(): void {
    this.assignment.initFromRoute();
    this.multiSelect.initFromRoute();
    if (!this.restoreList()) this.loader.load(this.buildParams());
  }

  ngOnDestroy(): void {
    // A list that failed or never finished loading is better loaded anew.
    const complete = !this.isLoading() && this.loader.serverError() === null;
    this.memory.remember(complete ? this.visit : null, {
      recipes: this.recipes(),
      totalCount: this.totalCount(),
      currentPage: this.currentPage(),
      availableTags: this.availableTags(),
      isAiPowered: this.isAiPowered(),
      search: this.activeSearch(),
      sortBy: this.sortBy(),
      sortDirection: this.sortDirection(),
      filter: this.filter(),
    });
  }

  onSearchInput(event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    this.searchQuery.set(value);
    this.searchInput.set(value);
  }

  onSearchClear(): void {
    this.searchQuery.set('');
    // Also drops a search that is still waiting for its debounce.
    this.searchInput.set('');
    this.activeSearch.set('');
    this.reload();
  }

  onSortSelect(value: string): void {
    const option = RecipeListComponent.sortOptionList.find((entry) => entry.value === value);
    if (!option) return;
    this.sortBy.set(option.by);
    this.sortDirection.set(option.dir);
    this.reload();
  }

  onLoadMore(): void {
    this.loader.loadNextPage(this.buildParams());
  }

  toggleFilterPanel(): void {
    this.filterPanelOpen.update((open) => !open);
  }

  onToggleFavorite(identifier: string): void {
    this.loader.cancelRefresh();
    toggleFavoriteInList(this.recipes, identifier, (id) => this.recipeApi.toggleFavorite(id));
  }

  onFilterChange(value: RecipeFilterValue): void {
    this.filter.set(value);
    this.reload();
  }

  private restoreList(): boolean {
    const list = this.memory.recall();
    if (list === null) return false;

    this.searchQuery.set(list.search);
    this.searchInput.set(list.search);
    this.activeSearch.set(list.search);
    this.sortBy.set(list.sortBy);
    this.sortDirection.set(list.sortDirection);
    this.filter.set(list.filter);
    this.loader.restore(list);
    // The recipe may have been changed or deleted meanwhile. The assistant's answer is not asked for again.
    if (!list.isAiPowered) this.loader.refresh(this.buildParams());
    return true;
  }

  private reload(): void {
    this.multiSelect.clearSelection();

    // The assistant does not know the filters, so a filtered search is always a keyword search.
    const search = this.activeSearch();
    if (search !== '' && this.filterActiveCount() === 0 && this.chatSearch.isConversational(search)) {
      this.loader.loadFromChat(search, {
        pageSize: this.pageSize(),
        sortBy: this.sortBy(),
        sortDirection: this.sortDirection(),
      });
      return;
    }

    this.loader.load(this.buildParams());
  }

  private buildParams(): GetRecipesParams {
    const search = this.activeSearch();
    const filter = this.filter();
    return {
      pageSize: this.pageSize(),
      sortBy: this.sortBy(),
      sortDirection: this.sortDirection(),
      ...(search !== '' && { search }),
      ...(filter.tags.length > 0 && { tags: filter.tags }),
      ...(filter.difficulty !== null && { difficulty: filter.difficulty }),
      ...(filter.maxPrepTime !== null && { maxPrepTime: filter.maxPrepTime }),
      ...(filter.maxCookTime !== null && { maxCookTime: filter.maxCookTime }),
      ...(filter.favoritesOnly && { favorites: true }),
    };
  }
}
