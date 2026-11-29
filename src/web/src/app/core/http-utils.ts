import { HttpErrorResponse } from '@angular/common/http';

// Lấy thông điệp lỗi từ ProblemDetails / ValidationProblem của API
export function problemMessage(
  e: HttpErrorResponse,
  fallback = 'Có lỗi xảy ra, vui lòng thử lại.',
): string {
  const err = e.error;
  if (err?.errors) {
    const first = (Object.values(err.errors) as string[][]).flat()[0];
    if (typeof first === 'string') return first;
  }
  return err?.detail ?? err?.title ?? fallback;
}