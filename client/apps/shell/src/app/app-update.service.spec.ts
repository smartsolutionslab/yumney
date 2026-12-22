import { DOCUMENT, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { NavigationEnd, Router } from '@angular/router';
import { SwUpdate } from '@angular/service-worker';
import { CookingTimerService } from '@yumney/shared/models';
import { Subject } from 'rxjs';
import { AppUpdateService } from './app-update.service';

describe('AppUpdateService', () => {
  let versionUpdates: Subject<{ type: string }>;
  let routerEvents: Subject<unknown>;
  const hasActive = signal(false);
  const reload = vi.fn();

  function start(isEnabled = true): void {
    TestBed.configureTestingModule({
      providers: [
        { provide: SwUpdate, useValue: { isEnabled, versionUpdates } },
        { provide: Router, useValue: { events: routerEvents } },
        { provide: CookingTimerService, useValue: { hasActive } },
        { provide: DOCUMENT, useValue: { location: { reload }, querySelectorAll: () => [] } },
      ],
    });
    TestBed.inject(AppUpdateService).reloadWhenUpdated();
  }

  const navigate = () => routerEvents.next(new NavigationEnd(1, '/recipes', '/recipes'));

  beforeEach(() => {
    versionUpdates = new Subject();
    routerEvents = new Subject();
    reload.mockClear();
    hasActive.set(false);
  });

  it('should not reload the page the user is working on when an update is ready', () => {
    start();

    versionUpdates.next({ type: 'VERSION_READY' });

    expect(reload).not.toHaveBeenCalled();
  });

  it('should reload once when the user navigates after an update is ready', () => {
    start();

    versionUpdates.next({ type: 'VERSION_READY' });
    navigate();
    navigate();

    expect(reload).toHaveBeenCalledTimes(1);
  });

  it('should wait when a cooking timer is running', () => {
    start();
    hasActive.set(true);
    versionUpdates.next({ type: 'VERSION_READY' });

    navigate();
    expect(reload).not.toHaveBeenCalled();

    hasActive.set(false);
    navigate();
    expect(reload).toHaveBeenCalledTimes(1);
  });

  it('should not reload on navigation when no update is ready', () => {
    start();

    versionUpdates.next({ type: 'VERSION_DETECTED' });
    navigate();

    expect(reload).not.toHaveBeenCalled();
  });

  it('should do nothing when the service worker is disabled', () => {
    start(false);

    versionUpdates.next({ type: 'VERSION_READY' });
    navigate();

    expect(reload).not.toHaveBeenCalled();
  });
});
