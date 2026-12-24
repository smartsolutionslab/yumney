import { Component, ChangeDetectionStrategy, computed, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslocoModule } from '@jsverse/transloco';
import { Subscription } from 'rxjs';
import { RecipeApiService, type CookableRecipeListItem, type GetCookableRecipesParams } from '../api';
import { createAsyncState, ERROR_MAPS, ROUTES, UI } from '@yumney/shared/models';
import {
  ButtonComponent,
  EmptyStateComponent,
  InfiniteScrollDirective,
  MessageBannerComponent,
  StaggerNewItemsDirective,
  IconComponent,
} from '@yumney/ui';

@Component({
  selector: 'yn-cookable-recipes',
  imports: [
    TranslocoModule,
    RouterLink,
    IconComponent,
    InfiniteScrollDirective,
    StaggerNewItemsDirective,
    ButtonComponent,
    EmptyStateComponent,
    MessageBannerComponent,
  ],
  templateUrl: './cookable-recipes.component.html',
  styleUrl: './cookable-recipes.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CookableRecipesComponent implements OnInit {
  protected readonly ROUTES = ROUTES;

  private recipeApi = inject(RecipeApiService);
  private asyncState = createAsyncState();
  private currentRequest?: Subscription;

  recipes = signal<CookableRecipeListItem[]>([]);
  totalCount = signal(0);
  currentPage = signal(1);
  pageSize = signal(UI.DEFAULT_PAGE_SIZE);
  fullMatchOnly = signal(false);
  isLoading = this.asyncState.isLoading;
  serverError = this.asyncState.serverError;

  hasMore = computed(() => this.recipes().length < this.totalCount());

  ngOnInit(): void {
    this.load(1);
  }

  onToggleFullMatchOnly(): void {
    this.fullMatchOnly.update((value) => !value);
    this.recipes.set([]);
    this.totalCount.set(0);
    this.load(1);
  }

  onLoadMore(): void {
    this.load(this.currentPage() + 1);
  }

  protected tierKey(item: CookableRecipeListItem): string {
    return item.tier === 'Full' ? 'recipes.cookable.tier.full' : 'recipes.cookable.tier.near';
  }

  private load(page: number): void {
    const params: GetCookableRecipesParams = {
      page,
      pageSize: this.pageSize(),
      ...(this.fullMatchOnly() && { fullMatchOnly: true }),
    };

    this.currentRequest?.unsubscribe();
    this.currentRequest = this.asyncState.execute(this.recipeApi.getCookableRecipes(params), ERROR_MAPS.recipes.cookable, (response) => {
      this.currentPage.set(page);
      this.totalCount.set(response.totalCount);
      this.recipes.update((existing) => (page === 1 ? response.items : [...existing, ...response.items]));
    });
  }
}
