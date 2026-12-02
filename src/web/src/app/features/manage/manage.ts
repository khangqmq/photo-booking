import { Component, inject, input, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { HttpErrorResponse, httpResource } from '@angular/common/http';
import { BookingApi } from '../../core/booking.api';
import { BookingDto } from '../../core/models/booking.model';
import { BookingPricingSummary } from '../../shared/booking-pricing/booking-pricing';

@Component({
  selector: 'app-manage',
  imports: [DatePipe, BookingPricingSummary],
  templateUrl: './manage.html',
})
export class Manage {
  // Lấy từ :token trên URL nhờ withComponentInputBinding()
  token = input.required<string>();

  private api = inject(BookingApi);

  booking = httpResource<BookingDto>(() => '/api/bookings/manage/' + this.token());

  cancelling = signal(false);
  message = signal<string | null>(null);

  statusLabel(status: string): string {
    switch (status) {
      case 'Pending': return 'Chờ xác nhận';
      case 'Confirmed': return 'Đã xác nhận';
      case 'Cancelled': return 'Đã hủy';
      case 'Completed': return 'Đã hoàn thành';
      default: return status;
    }
  }

  cancel() {
    if (!confirm('Bạn chắc chắn muốn hủy lịch này?')) {
      return;
    }

    this.cancelling.set(true);
    this.message.set(null);

    this.api.cancel(this.token()).subscribe({
      next: () => {
        this.cancelling.set(false);
        this.message.set('Đã hủy lịch.');
        this.booking.reload();
      },
      error: (e: HttpErrorResponse) => {
        this.cancelling.set(false);
        // Hiển thị đúng thông điệp lỗi API trả về (ví dụ chỉ được hủy trước 24 giờ)
        this.message.set(e.error?.detail ?? e.error?.title ?? 'Có lỗi xảy ra, vui lòng thử lại.');
      },
    });
  }
}
