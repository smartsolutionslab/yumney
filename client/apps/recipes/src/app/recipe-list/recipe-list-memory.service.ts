import { Injectable, inject } from '@angular/core';
import { NavigationStart, Router } from '@angular/router';
import type { RecipeFilterValue } from '@yumney/ui';
import type { LoadedRecipes } from './recipe-list-loader.service';

export interface RememberedRecipeList extends LoadedRecipes {
  search: string;
  sortBy: 'Name' | 'Date' | 'Rating';
  sortDirection: 'Ascending' | 'Descending';
  filter: RecipeFilterValue;
}

/**
 * Remembers the list the user left, so going back from a recipe shows the same
 * search and the same pages, and the router can restore the scroll position.
 * Only going back restores it; opening the list from the menu starts afresh.
 */
@Injectable({ providedIn: 'root' })
export class RecipeListMemoryService {
  private router = inject(Router);
  private last: { visit: number; list: RememberedRecipeList } | null = null;
  private returningTo: number | null = null;

  constructor() {
    this.router.events.subscribe((event) => {
      if (event instanceof NavigationStart) this.returningTo = event.restoredState?.navigationId ?? null;
    });
  }

  /** Identifies the history entry the list is shown in. Only known while the page is being created. */
  currentVisit(): number | null {
    return this.router.currentNavigation()?.id ?? null;
  }

  remember(visit: number | null, list: RememberedRecipeList): void {
    this.last = visit === null ? null : { visit, list };
  }

  /** The list as it was left, if the user is returning to exactly that history entry. */
  recall(): RememberedRecipeList | null {
    return this.last !== null && this.last.visit === this.returningTo ? this.last.list : null;
  }
}
