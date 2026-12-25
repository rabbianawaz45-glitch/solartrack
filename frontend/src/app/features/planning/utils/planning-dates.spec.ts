import { addCalendarDays, mondayOfWeek, weekDates } from './planning-dates';

describe('planning date helpers', () => {
  it('finds the Monday and seven calendar dates for a week', () => {
    const monday = mondayOfWeek('2026-12-10');
    expect(monday).toBe('2026-12-07');
    expect(weekDates(monday)).toEqual([
      '2026-12-07',
      '2026-12-08',
      '2026-12-09',
      '2026-12-10',
      '2026-12-11',
      '2026-12-12',
      '2026-12-13'
    ]);
  });

  it('moves a local calendar date across month boundaries without converting its time zone', () => {
    expect(addCalendarDays('2026-12-31', 1)).toBe('2027-01-01');
  });
});
