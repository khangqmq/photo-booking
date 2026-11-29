import { Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { HttpErrorResponse, httpResource } from '@angular/common/http';
import { AdminApi } from '../../../core/admin.api';
import { AdminBookingDto } from '../../../core/models/admin.model';
import { statusClass, statusLabel } from '../../../core/booking-status';
import { addDays, dateInVietnam, dayLabelVi, todayInVietnam } from '../../../core/date-utils';
import { problemMessage } from '../../../core/http-utils';

@Component({
  selector: 'app-dashboard',
  imports: [DatePipe],
  templateUrl: './dashboard.html',
})
export class Dashboard {
  private api = inject(AdminApi);

  from = signal(todayInVietnam());
  to = signal(addDays(todayInVietnam(), 6));
  status = signal('');

  busyId = signal<string | null>(null);
  message = signal<string | null>(null);

  statusLabel = statusLabel;
  statusClass = statusClass;
  dayLabel = dayLabelVi;

  bookings = httpResource<AdminBookingDto[]>(() => {
    const p = new URLSearchParams({ from: this.from(), to: this.to() });
    if (this.status()) p.set('status', this.status());
    return '/api/admin/bookings?' + p.toString();
  });

  // Nhóm đơn theo ngày (giờ Việt Nam)
  groups = computed(() => {
    const map = new Map<string, AdminBookingDto[]>();
    for (const b of this.bookings.value() ?? []) {
      const day = dateInVietnam(b.startUtc);
      let list = map.get(day);
      if (!list) {
        list = [];
        map.set(day, list);
      }
      list.push(b);
    }
    return [...map.entries()].map(([day, items]) => ({ day, items }));
  });

  setFrom(e: Event) {
    const v = (e.target as HTMLInputElement).value;
    if (!v) return;
    this.from.set(v);
    if (this.to() < v) this.to.set(v);
  }

  setTo(e: Event) {
    const v = (e.target as HTMLInputElement).value;
    if (!v) return;
    this.to.set(v);
    if (this.from() > v) this.from.set(v);
  }

  setStatus(e: Event) {
    this.status.set((e.target as HTMLSelectElement).value);
  }

  setRange(days: number) {
    this.from.set(todayInVietnam());
    this.to.set(addDays(todayInVietnam(), days));
  }

  confirm(b: AdminBookingDto) {
    this.busyId.set(b.id);
    this.message.set(null);
    this.api.confirmBooking(b.id, b.version).subscribe({
      next: () => this.finish('Đã xác nhận đơn của ' + b.customerName + '.'),
      error: (e: HttpErrorResponse) => this.finish(problemMessage(e)),
    });
  }

  cancel(b: AdminBookingDto) {
    const reason = prompt('Lý do hủy (không bắt buộc, sẽ gửi cho khách):');
    if (reason === null) return; // bấm Hủy bỏ hộp thoại
    this.busyId.set(b.id);
    this.message.set(null);
    this.api.cancelBooking(b.id, b.version, reason).subscribe({
      next: () => this.finish('Đã hủy đơn của ' + b.customerName + '.'),
      error: (e: HttpErrorResponse) => this.finish(problemMessage(e)),
    });
  }

  private finish(msg: string) {
    this.busyId.set(null);
    this.message.set(msg);
    this.bookings.reload(); // luôn tải lại để lấy version mới nhất
  }
}