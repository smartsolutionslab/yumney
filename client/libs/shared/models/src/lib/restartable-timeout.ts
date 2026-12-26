import { DestroyRef, inject } from '@angular/core';

export interface RestartableTimeout {
  /** Starts the timeout, or starts it over when it is already running. */
  start(): void;
}

/**
 * Runs `callback` `ms` after the latest `start()`. For messages that hide
 * themselves: a timer left over from an earlier message must not hide the
 * next one too early.
 *
 * Must be called from an injection context; the timeout is cleared on teardown.
 */
export function createRestartableTimeout(ms: number, callback: () => void): RestartableTimeout {
  let timeoutId: ReturnType<typeof setTimeout> | undefined;
  inject(DestroyRef).onDestroy(() => clearTimeout(timeoutId));

  return {
    start: () => {
      clearTimeout(timeoutId);
      timeoutId = setTimeout(callback, ms);
    },
  };
}
