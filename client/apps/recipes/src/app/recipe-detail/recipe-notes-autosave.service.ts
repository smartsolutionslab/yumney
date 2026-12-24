import { DestroyRef, Injectable, WritableSignal, inject, signal } from '@angular/core';
import { catchError, concatMap, EMPTY, Observable, Subject, tap } from 'rxjs';
import { debouncedEffect } from '@yumney/shared/models';
import { RecipeApiService, RecipeDetail } from '../api';

const NOTES_AUTOSAVE_DEBOUNCE_MS = 400;
const SAVED_INDICATOR_MS = 2000;

interface NotesSave {
  identifier: string;
  notes: string | null;
}

@Injectable()
export class RecipeNotesAutosaveService {
  private api = inject(RecipeApiService);
  private destroyRef = inject(DestroyRef);

  readonly draft = signal('');
  readonly saved = signal(false);
  private input = signal('');
  private recipeRef: WritableSignal<RecipeDetail | null> | null = null;
  private saves = new Subject<NotesSave>();
  private lastQueued: string | null | undefined;
  private savedIndicatorTimer: ReturnType<typeof setTimeout> | null = null;

  constructor() {
    // One after the other, so the last edit wins. Saves are not cancelled when
    // the user leaves the page, and an edit still waiting is saved then.
    this.saves.pipe(concatMap((save) => this.save(save))).subscribe();
    debouncedEffect(this.input, NOTES_AUTOSAVE_DEBOUNCE_MS, (value) => this.queueSave(value), { flushOnDestroy: true });
    this.destroyRef.onDestroy(() => this.clearSavedIndicatorTimer());
  }

  attach(recipeRef: WritableSignal<RecipeDetail | null>): void {
    this.recipeRef = recipeRef;
    this.lastQueued = recipeRef()?.notes ?? null;
    this.draft.set(this.lastQueued ?? '');
  }

  update(value: string): void {
    this.draft.set(value);
    this.saved.set(false);
    this.input.set(value);
  }

  private queueSave(value: string): void {
    const recipe = this.recipeRef?.();
    if (!recipe) return;
    const notes = value.trim() || null;
    if (notes === this.lastQueued) return;
    this.lastQueued = notes;
    this.saves.next({ identifier: recipe.identifier, notes });
  }

  private save({ identifier, notes }: NotesSave): Observable<void> {
    return this.api.updateRecipeNotes(identifier, notes).pipe(
      tap(() => {
        // Only the notes: rating or favourite may have changed while saving.
        this.recipeRef?.update((recipe) => recipe && { ...recipe, notes });
        this.showSavedIndicator();
      }),
      // Autosave is intentionally best-effort — surface failures via the
      // saved=false signal (already set in update()) rather than a banner.
      // Forget the failed value so the next edit saves it again.
      catchError(() => {
        this.lastQueued = undefined;
        return EMPTY;
      }),
    );
  }

  private showSavedIndicator(): void {
    this.clearSavedIndicatorTimer();
    if (this.destroyRef.destroyed) return;
    this.saved.set(true);
    this.savedIndicatorTimer = setTimeout(() => {
      this.savedIndicatorTimer = null;
      this.saved.set(false);
    }, SAVED_INDICATOR_MS);
  }

  private clearSavedIndicatorTimer(): void {
    if (this.savedIndicatorTimer !== null) {
      clearTimeout(this.savedIndicatorTimer);
      this.savedIndicatorTimer = null;
    }
  }
}
