import { DOCUMENT, Injectable, inject } from '@angular/core';
import { NavigationEnd, Router } from '@angular/router';
import { SwUpdate } from '@angular/service-worker';
import { CookingTimerService } from '@yumney/shared/models';
import { filter, switchMap, take } from 'rxjs';

/**
 * Activates a new release with a page reload. A reload discards everything that
 * is not saved, so it waits for the next navigation, when the user has left the
 * form they were filling in, and never interrupts a running cooking timer.
 */
@Injectable({ providedIn: 'root' })
export class AppUpdateService {
  private readonly updates = inject(SwUpdate);
  private readonly router = inject(Router);
  private readonly timers = inject(CookingTimerService);
  private readonly document = inject(DOCUMENT);

  reloadWhenUpdated(): void {
    if (!this.updates.isEnabled) return;

    this.updates.versionUpdates
      .pipe(
        filter(({ type }) => type === 'VERSION_READY'),
        take(1),
        switchMap(() => this.router.events),
        filter((event) => event instanceof NavigationEnd && !this.timers.hasActive()),
        take(1),
      )
      .subscribe(() => this.document.location.reload());
  }
}
