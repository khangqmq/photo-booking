import { CurrencyPipe, DatePipe } from '@angular/common';
import { HttpErrorResponse, httpResource } from '@angular/common/http';
import { Component, computed, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { todayInVietnam } from '../../../core/date-utils';
import { problemMessage } from '../../../core/http-utils';
import { AdminBookingDto, RevenueReport } from '../../../core/models/admin.model';

@Component({
  selector: 'app-admin-revenue',
  imports: [CurrencyPipe, DatePipe, RouterLink],
  templateUrl: './admin-revenue.html',
})
export class AdminRevenue {
  private readonly today = todayInVietnam();
  readonly dates = signal({ from: this.today.slice(0, 8) + '01', to: this.today });
  readonly filterError = signal('');
  readonly pageSize = 20;
  readonly selection = signal<{ date: string; page: number } | null>(null);
  readonly bookings = httpResource<AdminBookingDto[]>(() => {
    const selected = this.selection();
    if (!selected) return undefined;
    return { url: '/api/admin/bookings', params: {
      from: selected.date, to: selected.date, status: 'Completed',
      page: selected.page, pageSize: this.pageSize,
    } };
  });
  readonly report = httpResource<RevenueReport>(() => {
    const { from, to } = this.dates();
    return { url: '/api/admin/revenue', params: { from, to } };
  });
  readonly error = computed(() => {
    const error = this.report.error();
    return error instanceof HttpErrorResponse ? problemMessage(error, 'Không tải được doanh thu.') : 'Không tải được doanh thu.';
  });

  apply(from: string, to: string): void {
    if (!from || !to || from > to) {
      this.filterError.set('Ngày kết thúc phải từ ngày bắt đầu trở đi.');
      return;
    }
    this.filterError.set('');
    this.selection.set(null);
    const current = this.dates();
    if (current.from === from && current.to === to) this.report.reload();
    else this.dates.set({ from, to });
  }
}
