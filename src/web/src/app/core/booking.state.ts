import { Injectable, computed, signal } from '@angular/core';
import { httpResource } from '@angular/common/http';
import { BookingDto, ServiceDto } from './models/booking.model';

@Injectable({
  providedIn: 'root',
})
export class BookingState {
  readonly service = signal<ServiceDto | null>(null);
  readonly date = signal<string | null>(null); // dạng 2026-12-01
  readonly slot = signal<string | null>(null); // ISO UTC, có hậu tố Z
  readonly confirmed = signal<BookingDto | null>(null);

  // Danh sách giờ trống: tự tải lại khi gói hoặc ngày đổi
  readonly slots = httpResource<string[]>(() => {
    const s = this.service();
    const d = this.date();

    // Chưa chọn gói hoặc ngày thì không gọi API
    if (!s || !d) {
      return undefined;
    }

    const params = new URLSearchParams({
      date: d,
      serviceId: String(s.id),
    });

    return '/api/availability?' + params.toString();
  });

  readonly ready = computed(
    () => !!this.service() && !!this.date() && !!this.slot(),
  );

  chooseService(s: ServiceDto) {
    this.service.set(s);
    this.slot.set(null);
  }

  chooseDate(d: string) {
    this.date.set(d);
    this.slot.set(null);
  }

  reset() {
    this.service.set(null);
    this.date.set(null);
    this.slot.set(null);
    this.confirmed.set(null);
  }
}