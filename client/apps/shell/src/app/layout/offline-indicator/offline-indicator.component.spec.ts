import { ComponentFixture, TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { OfflineIndicatorComponent } from './offline-indicator.component';
import { OfflineStatusService } from './offline-status.service';
import { setupTranslocoTesting } from '@yumney/shared/models';

const en = {
  layout: {
    offlineIndicator: {
      offline: 'You are offline. Some features may be unavailable.',
      backOnline: 'You are back online.',
    },
  },
};

describe('OfflineIndicatorComponent', () => {
  let fixture: ComponentFixture<OfflineIndicatorComponent>;
  let offlineStatusMock: {
    isOffline: ReturnType<typeof signal<boolean>>;
    justCameOnline: ReturnType<typeof signal<boolean>>;
  };

  beforeEach(async () => {
    offlineStatusMock = {
      isOffline: signal(false),
      justCameOnline: signal(false),
    };

    await TestBed.configureTestingModule({
      imports: [OfflineIndicatorComponent, setupTranslocoTesting(en)],
      providers: [{ provide: OfflineStatusService, useValue: offlineStatusMock }],
    }).compileComponents();

    fixture = TestBed.createComponent(OfflineIndicatorComponent);
    fixture.detectChanges();
  });

  it('should not show any banner when online', () => {
    const banners = fixture.nativeElement.querySelectorAll('.offline-banner, .online-banner');
    expect(banners.length).toBe(0);
  });

  it('should show offline banner when offline', () => {
    offlineStatusMock.isOffline.set(true);
    fixture.detectChanges();

    const banner = fixture.nativeElement.querySelector('.offline-banner');
    expect(banner).toBeTruthy();
    expect(banner.textContent).toContain('You are offline');
  });

  it('should have role="alert" on offline banner', () => {
    offlineStatusMock.isOffline.set(true);
    fixture.detectChanges();

    const banner = fixture.nativeElement.querySelector('.offline-banner');
    expect(banner.getAttribute('role')).toBe('alert');
  });

  it('should show back-online banner when justCameOnline', () => {
    offlineStatusMock.justCameOnline.set(true);
    fixture.detectChanges();

    const banner = fixture.nativeElement.querySelector('.online-banner');
    expect(banner).toBeTruthy();
    expect(banner.textContent).toContain('back online');
  });

  it('should have role="status" on back-online banner', () => {
    offlineStatusMock.justCameOnline.set(true);
    fixture.detectChanges();

    const banner = fixture.nativeElement.querySelector('.online-banner');
    expect(banner.getAttribute('role')).toBe('status');
  });

  it('should prioritize offline banner over back-online banner', () => {
    offlineStatusMock.isOffline.set(true);
    offlineStatusMock.justCameOnline.set(true);
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('.offline-banner')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('.online-banner')).toBeFalsy();
  });
});
