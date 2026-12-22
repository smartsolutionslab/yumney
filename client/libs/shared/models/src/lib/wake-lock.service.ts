import { Injectable, signal } from '@angular/core';

interface WakeLockSentinelLike {
  released: boolean;
  release(): Promise<void>;
  addEventListener(type: 'release', listener: () => void): void;
  removeEventListener(type: 'release', listener: () => void): void;
}

interface WakeLockNavigator {
  wakeLock?: { request(type: 'screen'): Promise<WakeLockSentinelLike> };
}

@Injectable({ providedIn: 'root' })
export class WakeLockService {
  readonly supported = signal(this.detectSupport());
  readonly active = signal(false);

  private sentinel: WakeLockSentinelLike | null = null;
  private visibilityHandler: (() => void) | null = null;
  private releaseListener: (() => void) | null = null;

  // What the caller asked for, as opposed to `active`: the browser takes the
  // lock away whenever the page is hidden, and we want it back afterwards.
  private wanted = false;

  async acquire(): Promise<void> {
    if (!this.supported()) return;
    this.wanted = true;
    this.installVisibilityHandler();
    await this.requestLock();
  }

  async release(): Promise<void> {
    this.wanted = false;
    this.removeVisibilityHandler();
    const sentinel = this.sentinel;
    if (sentinel) {
      if (this.releaseListener) sentinel.removeEventListener('release', this.releaseListener);
      this.releaseListener = null;
      this.sentinel = null;
      await this.releaseQuietly(sentinel);
    }
    this.active.set(false);
  }

  private async requestLock(): Promise<void> {
    const wakeLock = (navigator as unknown as WakeLockNavigator).wakeLock;
    if (!wakeLock || this.sentinel !== null) return;
    try {
      const sentinel = await wakeLock.request('screen');
      if (!this.wanted || this.sentinel !== null) {
        await this.releaseQuietly(sentinel);
        return;
      }
      this.sentinel = sentinel;
      this.active.set(true);
      this.releaseListener = () => {
        this.active.set(false);
        this.sentinel = null;
        this.releaseListener = null;
      };
      sentinel.addEventListener('release', this.releaseListener);
    } catch {
      this.active.set(false);
    }
  }

  private async releaseQuietly(sentinel: WakeLockSentinelLike): Promise<void> {
    try {
      await sentinel.release();
    } catch {
      /* ignore */
    }
  }

  private installVisibilityHandler(): void {
    if (this.visibilityHandler || typeof document === 'undefined') return;
    this.visibilityHandler = () => {
      if (document.visibilityState === 'visible' && this.wanted) {
        void this.requestLock();
      }
    };
    document.addEventListener('visibilitychange', this.visibilityHandler);
  }

  private removeVisibilityHandler(): void {
    if (this.visibilityHandler && typeof document !== 'undefined') {
      document.removeEventListener('visibilitychange', this.visibilityHandler);
      this.visibilityHandler = null;
    }
  }

  private detectSupport(): boolean {
    if (typeof navigator === 'undefined') return false;
    const nav = navigator as unknown as WakeLockNavigator;
    return nav.wakeLock != null;
  }
}
