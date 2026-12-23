import { DestroyRef, Signal, effect, inject } from '@angular/core';

/**
 * Runs `callback` after `ms` of quiet whenever `source` changes. Each new
 * change resets the timer; the latest value wins. The first run (the value
 * present at registration time) is skipped, matching `rxjs.skip(1)`.
 *
 * Must be called from an injection context — the underlying `effect` ties
 * its lifetime to the surrounding injector. Pending timeouts are cleared
 * on each re-run and on teardown; with `flushOnDestroy` a value still waiting
 * is delivered on teardown instead, for autosave.
 */
export function debouncedEffect<T>(
  source: Signal<T>,
  ms: number,
  callback: (value: T) => void,
  options: { flushOnDestroy?: boolean } = {},
): void {
  let firstRun = true;
  let pending: (() => void) | null = null;
  effect((onCleanup) => {
    const value = source();
    if (firstRun) {
      firstRun = false;
      return;
    }
    pending = () => {
      pending = null;
      callback(value);
    };
    const timeoutId = setTimeout(pending, ms);
    onCleanup(() => clearTimeout(timeoutId));
  });

  if (options.flushOnDestroy) inject(DestroyRef).onDestroy(() => pending?.());
}
