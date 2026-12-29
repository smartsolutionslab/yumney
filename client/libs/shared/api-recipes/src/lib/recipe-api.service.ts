import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Observable } from 'rxjs';
import { shareReplay, tap } from 'rxjs/operators';
import { fetchWithSession } from '@yumney/shared/auth';
import { API_ENDPOINTS } from '@yumney/shared/api-common';
import type { ImportRecipeRequest } from './import-recipe-request';
import type { ImportRecipeResponse } from './import-recipe-response';
import type { ImportStreamEvent } from './import-stream-event';
import type { SaveRecipeRequest } from './save-recipe-request';
import type { UpdateRecipeRequest } from './update-recipe-request';
import type { SavedRecipeResponse } from './saved-recipe-response';
import type { RecipeDetail } from './recipe-detail';
import type { RecipeListResponse } from './recipe-list-response';
import type { GetRecipesParams } from './get-recipes-params';
import type { CookableRecipeListResponse, GetCookableRecipesParams } from './cookable-recipe';
import type { RecognizedIngredientsResponse } from './recognized-ingredient';
import type { FavoriteState } from './favorite-state';
import { toQueryParams } from './query-params';

interface SseParserState {
  eventType: string | null;
}

@Injectable({ providedIn: 'root' })
export class RecipeApiService {
  private http = inject(HttpClient);
  private recipeCache = new Map<string, Observable<RecipeDetail>>();

  importRecipe(request: ImportRecipeRequest): Observable<ImportRecipeResponse> {
    return this.http.post<ImportRecipeResponse>(API_ENDPOINTS.recipes.import, request);
  }

  importFromText(text: string): Observable<ImportRecipeResponse> {
    return this.http.post<ImportRecipeResponse>(API_ENDPOINTS.recipes.importFromText, { text });
  }

  private static readonly SSE_TIMEOUT_MS = 60_000;

  // A restarting server drops its open streams; another instance can take over.
  private static readonly SSE_MAX_CONNECTIONS = 2;

  importRecipeStream(url: string): Observable<ImportStreamEvent> {
    return new Observable((subscriber) => {
      const abortController = new AbortController();
      // Have the timeout itself surface an error to subscribers. Without
      // this, the catch blocks in fetchSseStream / readSseBody guard
      // subscriber.error with `if (!signal.aborted)` — and a timeout-
      // induced abort sets signal.aborted=true, so the guard skips the
      // error and the Observable hangs forever (#430). Calling
      // subscriber.error from the timeout pre-empts the catch; if the
      // stream completed normally, RxJS makes subsequent error/complete
      // calls no-ops so this is safe.
      const timeout = setTimeout(() => {
        abortController.abort();
        // 504 mirrors the HTTP semantic: upstream took too long. Lets
        // consumers feed this straight into mapHttpError + ERROR_MAPS.
        subscriber.error(new HttpErrorResponse({ status: 504, statusText: 'Import timed out' }));
      }, RecipeApiService.SSE_TIMEOUT_MS);

      this.streamImport(url, abortController, subscriber).finally(() => clearTimeout(timeout));

      return () => {
        clearTimeout(timeout);
        abortController.abort();
      };
    });
  }

  private async streamImport(
    url: string,
    abortController: AbortController,
    subscriber: import('rxjs').Subscriber<ImportStreamEvent>,
  ): Promise<void> {
    for (let connection = 1; connection <= RecipeApiService.SSE_MAX_CONNECTIONS; connection++) {
      const body = await this.openSseStream(url, abortController, subscriber);
      if (!body) return;

      const finished = await this.readSseBody(body, abortController, subscriber);
      if (finished || abortController.signal.aborted) return;
    }

    // Same family as a failed connection: surface as 502 so consumers route
    // it through the unreachable error mapping.
    subscriber.error(new HttpErrorResponse({ status: 502, statusText: 'Connection lost' }));
  }

  private async openSseStream(
    url: string,
    abortController: AbortController,
    subscriber: import('rxjs').Subscriber<ImportStreamEvent>,
  ): Promise<ReadableStream<Uint8Array> | null> {
    const headers = { Accept: 'text/event-stream' };
    const { signal } = abortController;

    let response: Response;
    try {
      response = await fetchWithSession(API_ENDPOINTS.recipes.importStream(url), { headers, signal });
    } catch {
      if (!signal.aborted) {
        // 502 = couldn't reach the upstream (network failure before we got
        // any response). Lets mapHttpError pick the unreachable message.
        subscriber.error(new HttpErrorResponse({ status: 502, statusText: 'Connection failed' }));
      }
      return null;
    }

    if (!response.ok || !response.body) {
      subscriber.error(new HttpErrorResponse({ status: response.status, statusText: response.statusText }));
      return null;
    }

    return response.body;
  }

  /** Whether the stream delivered its result; false when it ended or broke before that. */
  private async readSseBody(
    body: ReadableStream<Uint8Array>,
    abortController: AbortController,
    subscriber: import('rxjs').Subscriber<ImportStreamEvent>,
  ): Promise<boolean> {
    const reader = body.getReader();
    const decoder = new TextDecoder();
    let buffer = '';
    // Persists across reader.read() calls. Without this, an event whose
    // `event:` line lands in one network chunk and its `data:` line in the
    // next gets dropped — local-scoped parseSseBuffer state (#bug
    // surfaced on chefkoch's ~1.5 KB chunk JSON, 2026-05-24) loses the
    // type between calls.
    const parserState: SseParserState = { eventType: null };

    try {
      while (true) {
        const { done, value } = await reader.read();
        if (done) return false;

        buffer += decoder.decode(value, { stream: true });
        const lines = buffer.split('\n');
        buffer = lines.pop() ?? '';

        const terminal = this.parseSseBuffer(lines, parserState, subscriber);
        if (terminal) {
          await reader.cancel();
          abortController.abort();
          subscriber.complete();
          return true;
        }
      }
    } catch {
      return false;
    }
  }

  private parseSseBuffer(lines: string[], state: SseParserState, subscriber: import('rxjs').Subscriber<ImportStreamEvent>): boolean {
    for (const line of lines) {
      if (line.startsWith('event: ')) {
        state.eventType = line.slice(7).trim();
      } else if (line.startsWith('data: ') && state.eventType) {
        const type = state.eventType as ImportStreamEvent['type'];
        subscriber.next({ type, data: line.slice(6) });

        if (type === 'done' || type === 'fail') return true;
        state.eventType = null;
      } else if (line === '') {
        // SSE spec: blank line dispatches/terminates the current event.
        // We dispatch on the data: line above (single-data-line shape used
        // by the server), so a blank line just resets the type accumulator.
        state.eventType = null;
      }
    }

    return false;
  }

  importFromPhotos(photos: File[]): Observable<ImportRecipeResponse> {
    const formData = new FormData();
    for (const photo of photos) {
      formData.append('photos', photo);
    }
    return this.http.post<ImportRecipeResponse>(API_ENDPOINTS.recipes.importFromPhotos, formData);
  }

  recognizeIngredients(photo: Blob): Observable<RecognizedIngredientsResponse> {
    const formData = new FormData();
    formData.append('photo', photo, 'scan.jpg');
    return this.http.post<RecognizedIngredientsResponse>(API_ENDPOINTS.recipes.recognizeIngredients, formData);
  }

  saveRecipe(request: SaveRecipeRequest): Observable<SavedRecipeResponse> {
    return this.http.post<SavedRecipeResponse>(API_ENDPOINTS.recipes.base, request);
  }

  updateRecipe(identifier: string, request: UpdateRecipeRequest): Observable<RecipeDetail> {
    return this.http
      .put<RecipeDetail>(API_ENDPOINTS.recipes.byIdentifier(identifier), request)
      .pipe(tap(() => this.invalidateRecipeCache(identifier)));
  }

  deleteRecipe(identifier: string): Observable<void> {
    return this.http.delete<void>(API_ENDPOINTS.recipes.byIdentifier(identifier)).pipe(tap(() => this.invalidateRecipeCache(identifier)));
  }

  getRecipeById(identifier: string): Observable<RecipeDetail> {
    let recipe = this.recipeCache.get(identifier);
    if (!recipe) {
      recipe = this.http.get<RecipeDetail>(API_ENDPOINTS.recipes.byIdentifier(identifier)).pipe(shareReplay(1));
      this.recipeCache.set(identifier, recipe);
    }
    return recipe;
  }

  invalidateRecipeCache(identifier: string): void {
    this.recipeCache.delete(identifier);
  }

  getCookableRecipes(params: GetCookableRecipesParams = {}): Observable<CookableRecipeListResponse> {
    return this.http.get<CookableRecipeListResponse>(API_ENDPOINTS.recipes.whatCanICook, { params: toQueryParams({ ...params }) });
  }

  getRecipes(params: GetRecipesParams = {}): Observable<RecipeListResponse> {
    return this.http.get<RecipeListResponse>(API_ENDPOINTS.recipes.base, { params: toQueryParams({ ...params }) });
  }

  // Records a cook-mode completion (US-121). The server publishes a
  // RecipeCookedIntegrationEvent which the Users module persists as activity.
  trackCooked(identifier: string): Observable<void> {
    return this.http.post<void>(API_ENDPOINTS.recipes.cooked(identifier), {});
  }

  rateRecipe(identifier: string, rating: number): Observable<void> {
    return this.http
      .post<void>(API_ENDPOINTS.recipes.rating(identifier), { rating })
      .pipe(tap(() => this.invalidateRecipeCache(identifier)));
  }

  updateRecipeNotes(identifier: string, notes: string | null): Observable<void> {
    return this.http.put<void>(API_ENDPOINTS.recipes.notes(identifier), { notes }).pipe(tap(() => this.invalidateRecipeCache(identifier)));
  }

  toggleFavorite(identifier: string): Observable<FavoriteState> {
    // Invalidate the in-memory shareReplay cache so a subsequent
    // getRecipeById refetches with the new isFavorite — without this the
    // detail page replays the pre-toggle response and shows aria-pressed
    // wrong on the favorite button (#427).
    return this.http
      .post<FavoriteState>(API_ENDPOINTS.recipes.favorite(identifier), {})
      .pipe(tap(() => this.invalidateRecipeCache(identifier)));
  }
}
