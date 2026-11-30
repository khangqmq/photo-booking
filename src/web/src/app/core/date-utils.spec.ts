import { addDays, dateInVietnam, dayLabelVi, todayInVietnam } from './date-utils';

describe('date-utils', () => {
  it('dateInVietnam đổi giờ UTC sang ngày theo giờ Việt Nam', () => {
    expect(dateInVietnam('2026-12-01T16:59:00Z')).toBe('2026-12-01');
    expect(dateInVietnam('2026-12-01T17:00:00Z')).toBe('2026-12-02');
  });

  it('todayInVietnam trả về dạng yyyy-MM-dd', () => {
    expect(todayInVietnam()).toMatch(/^\d{4}-\d{2}-\d{2}$/);
  });

  it('addDays cộng ngày qua tháng, qua năm và cả số âm', () => {
    expect(addDays('2026-12-30', 3)).toBe('2027-01-02');
    expect(addDays('2026-12-01', 0)).toBe('2026-12-01');
    expect(addDays('2026-03-01', -1)).toBe('2026-02-28');
  });

  it('dayLabelVi chứa ngày dạng dd/MM/yyyy', () => {
    expect(dayLabelVi('2026-12-07')).toContain('07/12/2026');
  });
});