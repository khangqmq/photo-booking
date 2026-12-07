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
  readonly slotUnavailable = signal(false);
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
    this.chooseSlot(null);
  }

  chooseDate(d: string) {
    this.date.set(d);
    this.chooseSlot(null);
  }

  chooseSlot(slot: string | null) {
    this.slot.set(slot);
    this.slotUnavailable.set(false);
  }

  markSlotUnavailable(slot: string) {
    if (this.slot() !== slot) return;
    this.slot.set(null);
    this.slotUnavailable.set(true);
    this.slots.reload();
  }

  reset() {
    this.service.set(null);
    this.date.set(null);
    this.chooseSlot(null);
    this.confirmed.set(null);
  }
}
