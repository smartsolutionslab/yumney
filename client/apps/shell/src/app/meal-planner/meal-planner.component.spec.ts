import { type WritableSignal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, Subject, throwError } from 'rxjs';
import { MealPlannerComponent } from './meal-planner.component';
import { MealPlanApiService, type WeeklyPlan } from '@yumney/shared/api-meal-plan';
import { setupTranslocoTesting } from '@yumney/shared/models';
import { provideYumneyIcons } from '@yumney/ui';

const en = {
  mealPlanner: {
    previousWeek: 'Previous',
    nextWeek: 'Next',
    loading: 'Loading...',
    servings: 'servings',
    clearSlot: 'Clear',
    retry: 'Retry',
  },
};

function pastPlan(): WeeklyPlan {
  return {
    week: '2024-W01',
    isExtendedMode: false,
    slots: emptyPlan.slots.map((slot, index) =>
      index === 0
        ? {
            ...slot,
            contentType: 'Recipe',
            recipeIdentifier: '11111111-1111-1111-1111-111111111111',
            recipeTitle: 'Lasagna',
            state: 'Cooked',
            isEmpty: false,
          }
        : slot,
    ),
  };
}

const emptyPlan: WeeklyPlan = {
  week: '2026-W15',
  isExtendedMode: false,
  slots: [
    {
      day: 'Monday',
      mealType: 'Dinner',
      contentType: 'Empty',
      state: 'Planned',
      recipeIdentifier: null,
      recipeTitle: null,
      servings: 4,
      freetextLabel: null,
      leftoverSourceDay: null,
      leftoverSourceMealType: null,
      isEmpty: true,
    },
    {
      day: 'Tuesday',
      mealType: 'Dinner',
      contentType: 'Empty',
      state: 'Planned',
      recipeIdentifier: null,
      recipeTitle: null,
      servings: 4,
      freetextLabel: null,
      leftoverSourceDay: null,
      leftoverSourceMealType: null,
      isEmpty: true,
    },
    {
      day: 'Wednesday',
      mealType: 'Dinner',
      contentType: 'Empty',
      state: 'Planned',
      recipeIdentifier: null,
      recipeTitle: null,
      servings: 4,
      freetextLabel: null,
      leftoverSourceDay: null,
      leftoverSourceMealType: null,
      isEmpty: true,
    },
    {
      day: 'Thursday',
      mealType: 'Dinner',
      contentType: 'Empty',
      state: 'Planned',
      recipeIdentifier: null,
      recipeTitle: null,
      servings: 4,
      freetextLabel: null,
      leftoverSourceDay: null,
      leftoverSourceMealType: null,
      isEmpty: true,
    },
    {
      day: 'Friday',
      mealType: 'Dinner',
      contentType: 'Empty',
      state: 'Planned',
      recipeIdentifier: null,
      recipeTitle: null,
      servings: 4,
      freetextLabel: null,
      leftoverSourceDay: null,
      leftoverSourceMealType: null,
      isEmpty: true,
    },
    {
      day: 'Saturday',
      mealType: 'Dinner',
      contentType: 'Empty',
      state: 'Planned',
      recipeIdentifier: null,
      recipeTitle: null,
      servings: 4,
      freetextLabel: null,
      leftoverSourceDay: null,
      leftoverSourceMealType: null,
      isEmpty: true,
    },
    {
      day: 'Sunday',
      mealType: 'Dinner',
      contentType: 'Empty',
      state: 'Planned',
      recipeIdentifier: null,
      recipeTitle: null,
      servings: 4,
      freetextLabel: null,
      leftoverSourceDay: null,
      leftoverSourceMealType: null,
      isEmpty: true,
    },
  ],
};

describe('MealPlannerComponent', () => {
  let fixture: ComponentFixture<MealPlannerComponent>;
  let apiMock: {
    getWeeklyPlan: ReturnType<typeof vi.fn>;
    clearSlot: ReturnType<typeof vi.fn>;
    copyPlanToWeek: ReturnType<typeof vi.fn>;
    generateShoppingList: ReturnType<typeof vi.fn>;
  };

  beforeEach(async () => {
    // jsdom has no scrollIntoView; the planner scrolls today's card into view after each load.
    Element.prototype.scrollIntoView = vi.fn();
    apiMock = {
      getWeeklyPlan: vi.fn().mockReturnValue(of(emptyPlan)),
      clearSlot: vi.fn().mockReturnValue(of(emptyPlan)),
      copyPlanToWeek: vi.fn().mockReturnValue(of(emptyPlan)),
      generateShoppingList: vi.fn().mockReturnValue(of({ itemsAdded: 3, staplesSkipped: 0 })),
    };

    await TestBed.configureTestingModule({
      imports: [MealPlannerComponent, setupTranslocoTesting(en)],
      providers: [provideYumneyIcons(), provideRouter([]), { provide: MealPlanApiService, useValue: apiMock }],
    }).compileComponents();

    fixture = TestBed.createComponent(MealPlannerComponent);
    await render();
  });

  async function render(): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  it('should create the component', () => {
    expect(fixture.componentInstance).toBeTruthy();
  });

  it('should render 7 day cards', () => {
    const cards = fixture.nativeElement.querySelectorAll('.day-card');
    expect(cards.length).toBe(7);
  });

  it('should show week label', () => {
    const h1 = fixture.nativeElement.querySelector('h1');
    expect(h1.textContent).toContain('W');
  });

  it('should call API on init', () => {
    expect(apiMock.getWeeklyPlan).toHaveBeenCalled();
  });

  it('should show empty slots with plus icon', () => {
    const emptySlots = fixture.nativeElement.querySelectorAll('.empty-slot');
    expect(emptySlots.length).toBe(7);
  });

  it('should show recipe when slot has content', async () => {
    const planWithRecipe = {
      ...emptyPlan,
      slots: emptyPlan.slots.map((s) => (s.day === 'Monday' ? { ...s, contentType: 'Recipe', recipeTitle: 'Pasta', isEmpty: false } : s)),
    };
    apiMock.getWeeklyPlan.mockReturnValue(of(planWithRecipe));

    fixture.componentInstance['onRetry']();
    await render();

    expect(fixture.nativeElement.textContent).toContain('Pasta');
  });

  it('should navigate to next week', () => {
    const initialCalls = apiMock.getWeeklyPlan.mock.calls.length;

    fixture.componentInstance['onNextWeek']();
    fixture.detectChanges();

    expect(apiMock.getWeeklyPlan.mock.calls.length).toBeGreaterThan(initialCalls);
  });

  it('should show error with retry on failure', async () => {
    apiMock.getWeeklyPlan.mockReturnValue(throwError(() => new Error('fail')));

    fixture.componentInstance['onRetry']();
    await render();

    expect(fixture.nativeElement.querySelector('.error')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('.retry-btn')).toBeTruthy();
  });

  it('should navigate to previous week', () => {
    const initialCalls = apiMock.getWeeklyPlan.mock.calls.length;

    fixture.componentInstance['onPreviousWeek']();
    fixture.detectChanges();

    expect(apiMock.getWeeklyPlan.mock.calls.length).toBeGreaterThan(initialCalls);
  });

  it('should call clearSlot API when clearing a slot', () => {
    fixture.componentInstance['onClearSlot']('Monday');

    expect(apiMock.clearSlot).toHaveBeenCalledWith(expect.any(Number), expect.any(Number), {
      day: 'Monday',
    });
  });

  it('should navigate to next week on left swipe (touch)', () => {
    const initialCalls = apiMock.getWeeklyPlan.mock.calls.length;
    const host: HTMLElement = fixture.nativeElement;

    host.dispatchEvent(new PointerEvent('pointerdown', { pointerType: 'touch', clientX: 300, clientY: 100 }));
    host.dispatchEvent(new PointerEvent('pointerup', { pointerType: 'touch', clientX: 200, clientY: 105 }));
    TestBed.tick();

    expect(apiMock.getWeeklyPlan.mock.calls.length).toBeGreaterThan(initialCalls);
  });

  it('should navigate to previous week on right swipe (touch)', () => {
    const initialCalls = apiMock.getWeeklyPlan.mock.calls.length;
    const host: HTMLElement = fixture.nativeElement;

    host.dispatchEvent(new PointerEvent('pointerdown', { pointerType: 'touch', clientX: 100, clientY: 100 }));
    host.dispatchEvent(new PointerEvent('pointerup', { pointerType: 'touch', clientX: 220, clientY: 95 }));
    TestBed.tick();

    expect(apiMock.getWeeklyPlan.mock.calls.length).toBeGreaterThan(initialCalls);
  });

  it('should ignore mouse drags — swipe is touch-only', () => {
    const initialCalls = apiMock.getWeeklyPlan.mock.calls.length;
    const host: HTMLElement = fixture.nativeElement;

    host.dispatchEvent(new PointerEvent('pointerdown', { pointerType: 'mouse', clientX: 300, clientY: 100 }));
    host.dispatchEvent(new PointerEvent('pointerup', { pointerType: 'mouse', clientX: 150, clientY: 100 }));

    expect(apiMock.getWeeklyPlan.mock.calls.length).toBe(initialCalls);
  });

  it('should ignore mostly-vertical drags (treat as scroll, not swipe)', () => {
    const initialCalls = apiMock.getWeeklyPlan.mock.calls.length;
    const host: HTMLElement = fixture.nativeElement;

    host.dispatchEvent(new PointerEvent('pointerdown', { pointerType: 'touch', clientX: 200, clientY: 100 }));
    host.dispatchEvent(new PointerEvent('pointerup', { pointerType: 'touch', clientX: 260, clientY: 300 }));

    expect(apiMock.getWeeklyPlan.mock.calls.length).toBe(initialCalls);
  });

  it('should hide the clear button on past-week slots (read-only)', async () => {
    const past = pastPlan();
    apiMock.getWeeklyPlan.mockReturnValue(of(past));
    fixture.componentInstance['year'].set(2024);
    fixture.componentInstance['weekNumber'].set(1);
    fixture.componentInstance['onRetry']();
    await render();

    expect(fixture.nativeElement.querySelector('.clear-btn')).toBeNull();
    expect(fixture.nativeElement.querySelector('[data-testid="meal-planner-past-badge"]')).toBeTruthy();
  });

  it('should show the copy-to-current button on past weeks with recipes', async () => {
    const past = pastPlan();
    apiMock.getWeeklyPlan.mockReturnValue(of(past));
    fixture.componentInstance['year'].set(2024);
    fixture.componentInstance['weekNumber'].set(1);
    fixture.componentInstance['onRetry']();
    await render();

    const copyBtn = fixture.nativeElement.querySelector('[data-testid="meal-planner-copy-to-current"]');
    expect(copyBtn).toBeTruthy();
  });

  it('should call copyPlanToWeek when copy button is clicked', async () => {
    const past = pastPlan();
    apiMock.getWeeklyPlan.mockReturnValue(of(past));
    fixture.componentInstance['year'].set(2024);
    fixture.componentInstance['weekNumber'].set(1);
    fixture.componentInstance['onRetry']();
    await render();

    fixture.componentInstance['onCopyToCurrentWeek']();

    expect(apiMock.copyPlanToWeek).toHaveBeenCalledWith(2024, 1, expect.any(Number), expect.any(Number));
  });

  it('should hide the generate-shopping-list button on past weeks', async () => {
    const past = pastPlan();
    apiMock.getWeeklyPlan.mockReturnValue(of(past));
    fixture.componentInstance['year'].set(2024);
    fixture.componentInstance['weekNumber'].set(1);
    fixture.componentInstance['onRetry']();
    await render();

    expect(fixture.nativeElement.querySelector('.generate-btn')).toBeNull();
  });

  it('should render a clickable clear button for populated slots', async () => {
    const planWithRecipe = {
      ...emptyPlan,
      slots: emptyPlan.slots.map((s) => (s.day === 'Monday' ? { ...s, contentType: 'Recipe', recipeTitle: 'Pasta', isEmpty: false } : s)),
    };
    apiMock.getWeeklyPlan.mockReturnValue(of(planWithRecipe));
    fixture.componentInstance['onRetry']();
    await render();

    const clearBtn: HTMLButtonElement | null = fixture.nativeElement.querySelector('.clear-btn');
    expect(clearBtn).toBeTruthy();
    clearBtn?.click();

    expect(apiMock.clearSlot).toHaveBeenCalledWith(expect.any(Number), expect.any(Number), {
      day: 'Monday',
    });
  });

  it('should keep the newer week when the answer for an earlier one arrives late', async () => {
    const earlier = new Subject<WeeklyPlan>();
    apiMock.getWeeklyPlan.mockReturnValueOnce(earlier).mockReturnValueOnce(of(pastPlan()));
    fixture.componentInstance['onNextWeek']();
    TestBed.tick();
    fixture.componentInstance['onNextWeek']();
    await render();

    earlier.next(emptyPlan);
    fixture.detectChanges();

    expect(earlier.observed).toBe(false);
    expect(fixture.componentInstance['plan']()?.week).toBe('2024-W01');
  });

  it('should not show the answer to clearing a slot in another week', async () => {
    const cleared = new Subject<WeeklyPlan>();
    apiMock.clearSlot.mockReturnValue(cleared);
    fixture.componentInstance['onClearSlot']('Monday');
    fixture.componentInstance['onNextWeek']();
    await render();

    cleared.next(pastPlan());

    expect(fixture.componentInstance['plan']()).toBe(emptyPlan);
  });

  it('should show the shopping result only in the week it belongs to', async () => {
    fixture.componentInstance['onGenerateShoppingList']();
    expect(fixture.componentInstance['shoppingResult']()?.itemsAdded).toBe(3);

    fixture.componentInstance['onNextWeek']();
    expect(fixture.componentInstance['shoppingResult']()).toBeNull();

    const late = new Subject<{ itemsAdded: number; staplesSkipped: number }>();
    apiMock.generateShoppingList.mockReturnValue(late);
    fixture.componentInstance['onGenerateShoppingList']();
    fixture.componentInstance['onNextWeek']();
    late.next({ itemsAdded: 5, staplesSkipped: 0 });
    expect(fixture.componentInstance['shoppingResult']()).toBeNull();
  });

  it('should show the shopping result for its full time when a second list is generated', () => {
    vi.useFakeTimers();
    try {
      const { componentInstance } = fixture;
      componentInstance['onGenerateShoppingList']();
      vi.advanceTimersByTime(3000);
      componentInstance['onGenerateShoppingList']();

      vi.advanceTimersByTime(4999);
      expect(componentInstance['shoppingResult']()?.itemsAdded).toBe(3);
      vi.advanceTimersByTime(1);
      expect(componentInstance['shoppingResult']()).toBeNull();
    } finally {
      vi.useRealTimers();
    }
  });

  it('should load the current week after copying when the user is already there', async () => {
    const { year, weekNumber } = fixture.componentInstance as unknown as Record<'year' | 'weekNumber', WritableSignal<number>>;
    const current = { year: year(), week: weekNumber() };
    const copied = new Subject<WeeklyPlan>();
    apiMock.copyPlanToWeek.mockReturnValue(copied);
    year.set(2024);
    weekNumber.set(1);
    fixture.componentInstance['onCopyToCurrentWeek']();
    year.set(current.year);
    weekNumber.set(current.week);
    await render();
    apiMock.getWeeklyPlan.mockClear();

    copied.next(emptyPlan);
    await render();

    expect(apiMock.getWeeklyPlan).toHaveBeenCalledWith(current.year, current.week);
  });

  it('should reach week 53 and then week 1 when paging over the end of a long year', () => {
    const component = fixture.componentInstance;
    component['year'].set(2026);
    component['weekNumber'].set(52);

    component['onNextWeek']();
    expect(component['weekLabel']()).toBe('2026-W53');

    component['onNextWeek']();
    expect(component['weekLabel']()).toBe('2027-W01');

    component['onPreviousWeek']();
    expect(component['weekLabel']()).toBe('2026-W53');
  });

  it('should mark today only in the current week', () => {
    const todayCards = () => fixture.nativeElement.querySelectorAll('.day-card.today').length;
    expect(todayCards()).toBe(1);

    fixture.componentInstance['onNextWeek']();
    fixture.detectChanges();

    expect(todayCards()).toBe(0);
  });
});
