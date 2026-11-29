const VN = 'Asia/Ho_Chi_Minh';

// Ngày theo giờ Việt Nam, dạng yyyy-MM-dd
export function dateInVietnam(value: string | Date): string {
  return new Intl.DateTimeFormat('en-CA', { timeZone: VN }).format(new Date(value));
}

export function todayInVietnam(): string {
  return dateInVietnam(new Date());
}

export function addDays(date: string, days: number): string {
  const d = new Date(date + 'T12:00:00+07:00');
  d.setUTCDate(d.getUTCDate() + days);
  return dateInVietnam(d);
}

// Ví dụ: "Thứ Ba, 01/12/2026"
export function dayLabelVi(date: string): string {
  return new Intl.DateTimeFormat('vi-VN', {
    timeZone: VN,
    weekday: 'long',
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
  }).format(new Date(date + 'T12:00:00+07:00'));
}