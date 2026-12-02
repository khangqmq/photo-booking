
import { Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { HttpErrorResponse, httpResource } from '@angular/common/http';
import { RouterLink } from '@angular/router';

import { AdminApi } from '../../../core/admin.api';
import { AdminBookingDto } from '../../../core/models/admin.model';
import { statusClass, statusLabel } from '../../../core/booking-status';

import {
  addDays,
  dateInVietnam,
  dayLabelVi,
  todayInVietnam,
} from '../../../core/date-utils';

import { problemMessage } from '../../../core/http-utils';

@Component({
  selector: 'app-dashboard',
  imports: [DatePipe, RouterLink],
  templateUrl: './dashboard.html',
})
export class Dashboard {
  private api = inject(AdminApi);

  // -------------------- Phân trang --------------------

  page = signal(1);
  readonly pageSize = 20;

  previousPage(): void {
    this.page.update((p) => Math.max(1, p - 1));
  }

  nextPage(): void {
    const count = this.bookings.value()?.length ?? 0;

    if (count === this.pageSize) {
      this.page.update((p) => p + 1);
    }
  }

  // -------------------- Bộ lọc --------------------

  from = signal(todayInVietnam());
  to = signal(addDays(todayInVietnam(), 6));
  status = signal('');

  // -------------------- Trạng thái UI --------------------

  busyId = signal<string | null>(null);
  message = signal<string | null>(null);

  statusLabel = statusLabel;
  statusClass = statusClass;
  dayLabel = dayLabelVi;

  // -------------------- Lấy danh sách booking --------------------

  bookings = httpResource<AdminBookingDto[]>(() => {
    const params = new URLSearchParams({
      from: this.from(),
      to: this.to(),
    });

    params.set('page', String(this.page()));
    params.set('pageSize', String(this.pageSize));

    if (this.status()) {
      params.set('status', this.status());
    }

    return '/api/admin/bookings?' + params.toString();
  });

  // -------------------- Nhóm booking theo ngày --------------------

  groups = computed(() => {
    const map = new Map<string, AdminBookingDto[]>();

    for (const booking of this.bookings.value() ?? []) {
      const day = dateInVietnam(booking.startUtc);

      let list = map.get(day);

      if (!list) {
        list = [];
        map.set(day, list);
      }

      list.push(booking);
    }

    return [...map.entries()].map(([day, items]) => ({
      day,
      items,
    }));
  });

  // -------------------- Đổi ngày bắt đầu --------------------

  setFrom(event: Event): void {
    const value = (event.target as HTMLInputElement).value;

    if (!value) return;

    this.page.set(1);
    this.from.set(value);

    if (this.to() < value) {
      this.to.set(value);
    }
  }

  // -------------------- Đổi ngày kết thúc --------------------

  setTo(event: Event): void {
    const value = (event.target as HTMLInputElement).value;

    if (!value) return;

    this.page.set(1);
    this.to.set(value);

    if (this.from() > value) {
      this.from.set(value);
    }
  }

  // -------------------- Lọc trạng thái --------------------

  setStatus(event: Event): void {
    this.page.set(1);

    this.status.set(
      (event.target as HTMLSelectElement).value
    );
  }

  // -------------------- Chọn nhanh khoảng ngày --------------------

  setRange(days: number): void {
    this.page.set(1);
    this.from.set(todayInVietnam());
    this.to.set(addDays(todayInVietnam(), days));
  }

  // -------------------- Xác nhận booking --------------------

  confirm(booking: AdminBookingDto): void {
    this.busyId.set(booking.id);
    this.message.set(null);

    this.api
      .confirmBooking(booking.id, booking.version)
      .subscribe({
        next: () => {
          this.finish(
            'Đã xác nhận đơn của ' + booking.customerName + '.'
          );
        },

        error: (error: HttpErrorResponse) => {
          this.finish(problemMessage(error));
        },
      });
  }

  // -------------------- Hủy booking --------------------

  cancel(booking: AdminBookingDto): void {
    const reason = prompt(
      'Lý do hủy (không bắt buộc, sẽ gửi cho khách):'
    );

    if (reason === null) {
      return;
    }

    this.busyId.set(booking.id);
    this.message.set(null);

    this.api
      .cancelBooking(
        booking.id,
        booking.version,
        reason
      )
      .subscribe({
        next: () => {
          this.finish(
            'Đã hủy đơn của ' + booking.customerName + '.'
          );
        },

        error: (error: HttpErrorResponse) => {
          this.finish(problemMessage(error));
        },
      });
  }

  // -------------------- Hoàn tất thao tác --------------------

  private finish(message: string): void {
    this.busyId.set(null);
    this.message.set(message);

    // Lấy lại danh sách cùng phiên bản dữ liệu mới.
    this.bookings.reload();
  }
}
