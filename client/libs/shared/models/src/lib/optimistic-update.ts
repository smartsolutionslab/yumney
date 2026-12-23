import { WritableSignal } from '@angular/core';
import { Observable } from 'rxjs';

/**
 * Applies an optimistic mutation to a signal-held object, fires the API call,
 * and rolls back the mutation on error. Triggers signal change detection by
 * shallow-cloning the value after both apply and rollback.
 *
 * The request is not cancelled when the component goes away: the user has
 * already seen the change, so it must reach the server.
 */
export interface OptimisticMutation<T> {
  apply: () => void;
  rollback: () => void;
  request: (value: T) => Observable<unknown>;
}

export function optimisticSignalUpdate<T extends object>(
  state: WritableSignal<T | null>,
  { apply, rollback, request }: OptimisticMutation<T>,
): void {
  const value = state();
  if (!value) return;

  apply();
  state.set({ ...value });

  request(value).subscribe({
    error: () => {
      rollback();
      state.set({ ...value });
    },
  });
}
