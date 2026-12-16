import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { setupTranslocoTesting, ToastService } from '@yumney/shared/models';
import { provideYumneyIcons } from '@yumney/ui';
import { ShoppingApiService, type ShoppingMode } from '../api';
import { ShoppingModeBarComponent } from './shopping-mode-bar.component';

const en = {
  shopping: {
    mode: {
      start: 'Start shopping',
      end: 'Finish shopping',
      active: 'Shopping in progress',
      activeSince: 'Shopping since {{time}}',
      ended: 'Shopping finished',
      endedWithChanges: 'Shopping finished — {{count}} item(s) were added while you were out',
    },
    errors: { shoppingModeFailed: 'Could not update shopping mode.' },
  },
};

const inactive: ShoppingMode = { isActive: false, startedAt: null, pendingChangesCount: 0 };
const active: ShoppingMode = { isActive: true, startedAt: '2026-12-16T10:00:00Z', pendingChangesCount: 0 };

describe('ShoppingModeBarComponent', () => {
  let fixture: ComponentFixture<ShoppingModeBarComponent>;
  let toasts: ToastService;
  let apiMock: {
    getShoppingMode: ReturnType<typeof vi.fn>;
    startShoppingMode: ReturnType<typeof vi.fn>;
    endShoppingMode: ReturnType<typeof vi.fn>;
  };

  async function render(initial: ShoppingMode): Promise<void> {
    apiMock = {
      getShoppingMode: vi.fn().mockReturnValue(of(initial)),
      startShoppingMode: vi.fn().mockReturnValue(of(undefined)),
      endShoppingMode: vi.fn().mockReturnValue(of(undefined)),
    };

    await TestBed.configureTestingModule({
      imports: [ShoppingModeBarComponent, setupTranslocoTesting(en)],
      providers: [provideYumneyIcons(), { provide: ShoppingApiService, useValue: apiMock }],
    }).compileComponents();

    toasts = TestBed.inject(ToastService);
    toasts.clear();
    fixture = TestBed.createComponent(ShoppingModeBarComponent);
    fixture.detectChanges();
  }

  function button(testId: string): HTMLButtonElement | null {
    return fixture.nativeElement.querySelector(`[data-testid="${testId}"]`);
  }

  it('should offer to start shopping when no trip is running', async () => {
    await render(inactive);

    expect(button('shopping-mode-start')?.textContent).toContain('Start shopping');
  });

  it('should start a trip and then show the finish button', async () => {
    await render(inactive);
    apiMock.getShoppingMode.mockReturnValue(of(active));

    button('shopping-mode-start')?.click();
    fixture.detectChanges();

    expect(apiMock.startShoppingMode).toHaveBeenCalled();
    expect(button('shopping-mode-end')).toBeTruthy();
  });

  it('should end the trip accepting the changes made while shopping', async () => {
    await render(active);
    apiMock.getShoppingMode.mockReturnValueOnce(of(active)).mockReturnValue(of(inactive));

    button('shopping-mode-end')?.click();
    fixture.detectChanges();

    expect(apiMock.endShoppingMode).toHaveBeenCalledWith(true);
    expect(button('shopping-mode-start')).toBeTruthy();
  });

  it('should report how many items were added while shopping', async () => {
    await render(active);
    apiMock.getShoppingMode.mockReturnValueOnce(of({ ...active, pendingChangesCount: 2 })).mockReturnValue(of(inactive));

    button('shopping-mode-end')?.click();

    expect(toasts.toasts()[0]).toEqual(expect.objectContaining({ messageKey: 'shopping.mode.endedWithChanges', params: { count: 2 } }));
  });

  it('should show an error when the trip cannot be started', async () => {
    await render(inactive);
    apiMock.startShoppingMode.mockReturnValue(throwError(() => new Error('boom')));

    button('shopping-mode-start')?.click();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('[role="alert"]')?.textContent).toContain('Could not update shopping mode.');
  });
});
