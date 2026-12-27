import { Injectable, signal } from '@angular/core';
import { createRestartableTimeout, UI } from '@yumney/shared/models';

@Injectable({ providedIn: 'root' })
export class OfflineStatusService {
  readonly isOffline = signal(!navigator.onLine);
  readonly justCameOnline = signal(false);
  private readonly onlineToastTimeout = createRestartableTimeout(UI.ONLINE_TOAST_DURATION_MS, () => this.justCameOnline.set(false));

  constructor() {
    window.addEventListener('online', () => {
      this.isOffline.set(false);
      this.justCameOnline.set(true);
      this.onlineToastTimeout.start();
    });
    window.addEventListener('offline', () => this.isOffline.set(true));
  }
}
