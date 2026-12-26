import { Location } from '@angular/common';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Observable, of, Subject, throwError } from 'rxjs';
import { setupTranslocoTesting } from '@yumney/shared/models';
import { EMPTY_FILTER, provideYumneyIcons } from '@yumney/ui';
import { ChatApiService, GetRecipesParams, RecipeApiService, RecipeListItem, RecipeListResponse, ShoppingApiService } from '../api';
import { RecipeListComponent } from './recipe-list.component';

@Component({ template: 'detail' })
class DetailStubComponent {}

class IdleIntersectionObserver {
  observe = vi.fn();
  unobserve = vi.fn();
  disconnect = vi.fn();
}

function recipe(number: number, isFavorite = false): RecipeListItem {
  return {
    identifier: `r${number}`,
    title: `Recipe ${number}`,
    description: null,
    servings: 4,
    prepTimeMinutes: null,
    cookTimeMinutes: null,
    difficulty: null,
    imageUrl: null,
    createdAt: '2026-04-10T00:00:00Z',
    tags: [],
    isFavorite,
    rating: null,
    hasNotes: false,
  };
}

const stored = Array.from({ length: 150 }, (_, index) => recipe(index + 1));

function answer(params: GetRecipesParams, recipes = stored): Observable<RecipeListResponse> {
  const page = params.page ?? 1;
  const pageSize = params.pageSize ?? 20;
  return of({ items: recipes.slice((page - 1) * pageSize, page * pageSize), totalCount: recipes.length, page, pageSize });
}

describe('Returning to the recipe list', () => {
  let harness: RouterTestingHarness;
  let getRecipes: ReturnType<typeof vi.fn>;

  beforeEach(async () => {
    vi.stubGlobal('IntersectionObserver', IdleIntersectionObserver);
    getRecipes = vi.fn((params: GetRecipesParams) => answer(params));

    TestBed.configureTestingModule({
      imports: [setupTranslocoTesting({})],
      providers: [
        provideYumneyIcons(),
        provideRouter([
          { path: 'recipes', component: RecipeListComponent },
          { path: 'recipes/:identifier', component: DetailStubComponent },
        ]),
        { provide: RecipeApiService, useValue: { getRecipes, toggleFavorite: vi.fn(() => of({ isFavorite: true })) } },
        { provide: ShoppingApiService, useValue: {} },
        { provide: ChatApiService, useValue: {} },
      ],
    });
    TestBed.inject(Router).initialNavigation();
    harness = await RouterTestingHarness.create('/recipes');
  });

  afterEach(() => vi.unstubAllGlobals());

  function list(): RecipeListComponent {
    return harness.routeDebugElement?.componentInstance as RecipeListComponent;
  }

  async function goBack(): Promise<void> {
    TestBed.inject(Location).back();
    await vi.waitFor(() => expect(list()).toBeInstanceOf(RecipeListComponent));
    // The component exists before ngOnInit has restored the list.
    harness.detectChanges();
  }

  it('should show the loaded pages, sorting and filters again when going back', async () => {
    list().onSortSelect('name-asc');
    list().onFilterChange({ ...EMPTY_FILTER, favoritesOnly: true });
    list().onLoadMore();
    await harness.navigateByUrl('/recipes/r30');
    getRecipes.mockReturnValue(new Subject());

    await goBack();

    expect(list().recipes()).toHaveLength(40);
    expect(list().currentSort()).toBe('name-asc');
    expect(list().filter().favoritesOnly).toBe(true);
    expect(getRecipes).toHaveBeenLastCalledWith(expect.objectContaining({ page: 1, pageSize: 40, sortBy: 'Name', favorites: true }));
  });

  it('should pick up changes made meanwhile', async () => {
    await harness.navigateByUrl('/recipes/r1');
    getRecipes.mockImplementation((params: GetRecipesParams) => answer(params, [recipe(1, true), ...stored.slice(2)]));

    await goBack();

    expect(list().recipes()[0].isFavorite).toBe(true);
    expect(list().recipes()[1].identifier).toBe('r3');
    expect(list().totalCount()).toBe(149);
  });

  it('should ask for long lists in several parts', async () => {
    for (let page = 2; page <= 6; page++) list().onLoadMore();
    await harness.navigateByUrl('/recipes/r110');
    getRecipes.mockClear();

    await goBack();

    expect(getRecipes).toHaveBeenCalledTimes(2);
    expect(
      list()
        .recipes()
        .map(({ identifier }) => identifier),
    ).toEqual(stored.slice(0, 120).map(({ identifier }) => identifier));
  });

  it('should keep the list when updating it fails', async () => {
    await harness.navigateByUrl('/recipes/r1');
    getRecipes.mockReturnValue(throwError(() => new Error('offline')));

    await goBack();

    expect(list().recipes()).toHaveLength(20);
    expect(list().serverError()).toBeNull();
    expect(list().isUpdating()).toBe(false);
  });

  it('should not overwrite a favorite set while the update is running', async () => {
    await harness.navigateByUrl('/recipes/r1');
    const update = new Subject<RecipeListResponse>();
    getRecipes.mockReturnValue(update);
    await goBack();

    list().onToggleFavorite('r1');

    expect(update.observed).toBe(false);
    expect(list().recipes()[0].isFavorite).toBe(true);
  });

  it('should start afresh when the list is opened from the menu', async () => {
    list().onSortSelect('name-asc');
    await harness.navigateByUrl('/recipes/r1');

    await harness.navigateByUrl('/recipes');

    expect(list().currentSort()).toBe('date-desc');
  });
});
