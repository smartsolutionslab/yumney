import { signal } from '@angular/core';
import { TestBed, fakeAsync, flushMicrotasks, tick } from '@angular/core/testing';
import { of, Subject } from 'rxjs';
import { RecipeApiService, RecipeDetail } from '../api';
import { RecipeNotesAutosaveService } from './recipe-notes-autosave.service';

function buildRecipe(overrides: Partial<RecipeDetail> = {}): RecipeDetail {
  return {
    identifier: 'r1',
    title: 'Test',
    description: null,
    ingredients: [],
    steps: [],
    servings: 4,
    prepTimeMinutes: null,
    cookTimeMinutes: null,
    difficulty: null,
    imageUrl: null,
    rating: null,
    isFavorite: false,
    notes: null,
    sourceUrl: null,
    tags: [],
    ...overrides,
  } as RecipeDetail;
}

describe('RecipeNotesAutosaveService', () => {
  function createService(api: Partial<RecipeApiService>): RecipeNotesAutosaveService {
    TestBed.configureTestingModule({
      providers: [RecipeNotesAutosaveService, { provide: RecipeApiService, useValue: api }],
    });
    return TestBed.inject(RecipeNotesAutosaveService);
  }

  it('seeds the draft from the attached recipe notes', () => {
    const service = createService({ updateRecipeNotes: vi.fn() });
    const recipeRef = signal<RecipeDetail | null>(buildRecipe({ notes: 'existing' }));

    service.attach(recipeRef);

    expect(service.draft()).toBe('existing');
  });

  it('treats absent notes as an empty draft', () => {
    const service = createService({ updateRecipeNotes: vi.fn() });
    const recipeRef = signal<RecipeDetail | null>(buildRecipe({ notes: null }));

    service.attach(recipeRef);

    expect(service.draft()).toBe('');
  });

  it('update() sets the draft and clears saved', () => {
    const service = createService({ updateRecipeNotes: vi.fn() });
    const recipeRef = signal<RecipeDetail | null>(buildRecipe({ notes: 'old' }));
    service.attach(recipeRef);
    service.saved.set(true);

    service.update('typed');

    expect(service.draft()).toBe('typed');
    expect(service.saved()).toBe(false);
  });

  it('persists once after the debounce interval elapses', fakeAsync(() => {
    const updateRecipeNotes = vi.fn().mockReturnValue(of(undefined));
    const service = createService({ updateRecipeNotes });
    const recipeRef = signal<RecipeDetail | null>(buildRecipe({ notes: null }));
    service.attach(recipeRef);
    TestBed.tick();

    service.update('first');
    TestBed.tick();
    service.update('second');
    TestBed.tick();
    tick(399);

    expect(updateRecipeNotes).not.toHaveBeenCalled();

    tick(1);
    flushMicrotasks();

    expect(updateRecipeNotes).toHaveBeenCalledTimes(1);
    expect(updateRecipeNotes).toHaveBeenCalledWith('r1', 'second');
  }));

  it('should save an edit still waiting when the user leaves the page', fakeAsync(() => {
    const updateRecipeNotes = vi.fn().mockReturnValue(of(undefined));
    const service = createService({ updateRecipeNotes });
    service.attach(signal<RecipeDetail | null>(buildRecipe()));
    TestBed.tick();

    service.update('less salt');
    TestBed.tick();
    TestBed.resetTestingModule();

    expect(updateRecipeNotes).toHaveBeenCalledWith('r1', 'less salt');
  }));

  it('should keep changes made to the recipe while the notes are being saved', fakeAsync(() => {
    const response = new Subject<void>();
    const service = createService({ updateRecipeNotes: vi.fn().mockReturnValue(response) });
    const recipeRef = signal<RecipeDetail | null>(buildRecipe());
    service.attach(recipeRef);
    TestBed.tick();
    service.update('less salt');
    TestBed.tick();
    tick(400);

    recipeRef.update((recipe) => recipe && { ...recipe, isFavorite: true });
    response.next();

    expect(recipeRef()).toMatchObject({ notes: 'less salt', isFavorite: true });
    tick(2000);
  }));

  it('should save the original text again when it was restored during a save', fakeAsync(() => {
    const first = new Subject<void>();
    const updateRecipeNotes = vi.fn().mockReturnValueOnce(first).mockReturnValue(of(undefined));
    const service = createService({ updateRecipeNotes });
    service.attach(signal<RecipeDetail | null>(buildRecipe({ notes: 'old' })));
    TestBed.tick();
    service.update('new');
    TestBed.tick();
    tick(400);
    service.update('old');
    TestBed.tick();
    tick(400);

    expect(updateRecipeNotes).toHaveBeenCalledTimes(1);
    first.next();
    first.complete();

    expect(updateRecipeNotes).toHaveBeenLastCalledWith('r1', 'old');
    tick(2000);
  }));
});
