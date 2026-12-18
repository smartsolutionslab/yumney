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

  async acquire(): Promise<void> {
    const wakeLock = (navigator as unknown as WakeLockNavigator).wakeLock;
    if (!this.supported() || !wakeLock || this.sentinel !== null) {
      return;
    }
    try {
      const sentinel = await wakeLock.request('screen');
      this.sentinel = sentinel;
      this.active.set(true);
      this.releaseListener = () => {
        this.active.set(false);
        this.sentinel = null;
        this.releaseListener = null;
      };
      sentinel.addEventListener('release', this.releaseListener);
      this.installVisibilityHandler();
    } catch {
      this.active.set(false);
    }
  }

  async release(): Promise<void> {
    if (this.sentinel) {
      if (this.releaseListener) {
        this.sentinel.removeEventListener('release', this.releaseListener);
        this.releaseListener = null;
      }
      try {
        await this.sentinel.release();
      } catch {
        /* ignore */
      }
      this.sentinel = null;
    }
    this.active.set(false);
    this.removeVisibilityHandler();
  }

  private installVisibilityHandler(): void {
    if (this.visibilityHandler || typeof document === 'undefined') return;
    this.visibilityHandler = () => {
      if (document.visibilityState === 'visible' && this.sentinel === null && this.active()) {
        void this.acquire();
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
