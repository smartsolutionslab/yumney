import { DAY_NAMES, isoWeekOf, isToday, weeksInIsoYear } from './meal-planner-dates';

describe('DAY_NAMES', () => {
  it('starts on Monday and lists 7 days', () => {
    expect(DAY_NAMES).toEqual(['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday']);
  });
});

describe('isoWeekOf', () => {
  it.each([
    { date: new Date(2026, 11, 20), year: 2026, week: 51, day: 'a Sunday, the last day of its week' },
    { date: new Date(2026, 11, 21), year: 2026, week: 52, day: 'a Monday, the first day of its week' },
    { date: new Date(2026, 11, 23, 23, 59), year: 2026, week: 52, day: 'late in the evening' },
    { date: new Date(2026, 11, 28), year: 2026, week: 53, day: 'the start of a week 53' },
    { date: new Date(2027, 0, 1), year: 2026, week: 53, day: 'New Year in the last week of the old year' },
    { date: new Date(2027, 0, 4), year: 2027, week: 1, day: 'the first Monday of an ISO year' },
    { date: new Date(2025, 11, 29), year: 2026, week: 1, day: 'December in week 1 of the next year' },
    { date: new Date(2026, 6, 1), year: 2026, week: 27, day: 'summer time' },
  ])('should be $year-W$week on $day', ({ date, year, week }) => {
    expect(isoWeekOf(date)).toEqual({ year, week });
  });
});

describe('weeksInIsoYear', () => {
  it.each([
    [2024, 52],
    [2025, 52],
    [2026, 53],
    [2027, 52],
    [2032, 53],
  ])('should give %i %i weeks', (year, weeks) => {
    expect(weeksInIsoYear(year)).toBe(weeks);
  });
});

describe('isToday', () => {
  it('returns true for the day matching the supplied date', () => {
    // 2026-03-09 is a Monday.
    expect(isToday('Monday', new Date(2026, 2, 9))).toBe(true);
  });

  it('returns false for a non-matching day', () => {
    expect(isToday('Friday', new Date(2026, 2, 9))).toBe(false);
  });
});
