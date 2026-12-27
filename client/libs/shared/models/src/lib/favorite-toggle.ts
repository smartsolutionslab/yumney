import { WritableSignal } from '@angular/core';
import { Observable } from 'rxjs';

interface Favoritable {
  identifier: string;
  isFavorite: boolean;
}

/**
 * Optimistic favorite toggle for a single-item signal (e.g. recipe detail).
 * Flips isFavorite immediately, reverts on error, updates from server on success.
 *
 * The request is not cancelled when the component goes away: the user has
 * already seen the change, so it must reach the server.
 */
export function toggleFavoriteOnItem<T extends Favoritable>(
  state: WritableSignal<T | null>,
  apiCall: (identifier: string) => Observable<{ isFavorite: boolean }>,
): void {
  const item = state();
  if (!item) return;

  const original = item.isFavorite;
  const setFavorite = (isFavorite: boolean): void =>
    // The user may have moved on to another item by the time the server answers.
    state.update((current) => (current?.identifier === item.identifier ? { ...current, isFavorite } : current));

  setFavorite(!original);

  apiCall(item.identifier).subscribe({
    next: (result) => setFavorite(result.isFavorite),
    error: () => setFavorite(original),
  });
}

/**
 * Optimistic favorite toggle for a list signal (e.g. recipe list).
 * Flips the item in the array immediately, reverts on error, updates from server on success.
 *
 * The request is not cancelled when the component goes away: the user has
 * already seen the change, so it must reach the server.
 */
export function toggleFavoriteInList<T extends Favoritable>(
  state: WritableSignal<T[]>,
  identifier: string,
  apiCall: (identifier: string) => Observable<{ isFavorite: boolean }>,
): void {
  const item = state().find((entry) => entry.identifier === identifier);
  if (!item) return;

  const original = item.isFavorite;
  const setFavorite = (isFavorite: boolean): void =>
    state.update((items) => items.map((entry) => (entry.identifier === identifier ? { ...entry, isFavorite } : entry)));

  setFavorite(!original);

  apiCall(identifier).subscribe({
    next: (result) => setFavorite(result.isFavorite),
    error: () => setFavorite(original),
  });
}
