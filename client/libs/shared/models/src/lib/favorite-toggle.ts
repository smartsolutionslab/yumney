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
  state.set({ ...item, isFavorite: !original });

  apiCall(item.identifier).subscribe({
    next: (result) => {
      const current = state();
      if (current?.identifier === item.identifier) {
        state.set({ ...current, isFavorite: result.isFavorite });
      }
    },
    error: () => {
      const current = state();
      if (current?.identifier === item.identifier) {
        state.set({ ...current, isFavorite: original });
      }
    },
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
  const list = state();
  const initialIndex = list.findIndex((item) => item.identifier === identifier);
  if (initialIndex === -1) return;

  const originalFavorite = list[initialIndex].isFavorite;
  state.update((items) => {
    const index = items.findIndex((item) => item.identifier === identifier);
    if (index === -1) return items;
    const next = [...items];
    next[index] = { ...next[index], isFavorite: !originalFavorite };
    return next;
  });

  apiCall(identifier).subscribe({
    next: (result) => {
      state.update((items) => {
        const index = items.findIndex((item) => item.identifier === identifier);
        if (index === -1) return items;
        const next = [...items];
        next[index] = { ...next[index], isFavorite: result.isFavorite };
        return next;
      });
    },
    error: () => {
      state.update((items) => {
        const index = items.findIndex((item) => item.identifier === identifier);
        if (index === -1) return items;
        const next = [...items];
        next[index] = { ...next[index], isFavorite: originalFavorite };
        return next;
      });
    },
  });
}
