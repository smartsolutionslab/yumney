const MS_PER_DAY = 86_400_000;

export const DAY_NAMES = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday'] as const;

const JS_DAY_NAMES = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'] as const;

export interface IsoWeek {
  year: number;
  week: number;
}

/**
 * ISO 8601 week of a date, numbered like the API server does. The week belongs
 * to the year its Thursday falls in, so around New Year the week's year can
 * differ from the calendar year.
 */
export function isoWeekOf(date: Date = new Date()): IsoWeek {
  // UTC, so that a daylight-saving switch does not make a day shorter than 24 hours.
  const thursday = new Date(Date.UTC(date.getFullYear(), date.getMonth(), date.getDate()));
  const isoWeekday = thursday.getUTCDay() || 7;
  thursday.setUTCDate(thursday.getUTCDate() + 4 - isoWeekday);

  const year = thursday.getUTCFullYear();
  const dayOfYear = (thursday.getTime() - Date.UTC(year, 0, 1)) / MS_PER_DAY;
  return { year, week: Math.floor(dayOfYear / 7) + 1 };
}

/** 52 or 53. December 28 is always in the last week of its ISO year. */
export function weeksInIsoYear(year: number): number {
  return isoWeekOf(new Date(year, 11, 28)).week;
}

export function isToday(dayName: string, now: Date = new Date()): boolean {
  return JS_DAY_NAMES[now.getDay()] === dayName;
}
