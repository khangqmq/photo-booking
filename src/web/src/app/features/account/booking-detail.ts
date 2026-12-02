import { DatePipe } from '@angular/common';
import { HttpErrorResponse, httpResource } from '@angular/common/http';
import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { statusClass, statusLabel } from '../../core/booking-status';
import { BookingDto } from '../../core/models/booking.model';
import { BookingPricingSummary } from '../../shared/booking-pricing/booking-pricing';

@Component({
  selector: 'app-booking-detail',
  imports: [DatePipe, RouterLink, BookingPricingSummary],
  templateUrl: './booking-detail.html',
})
export class BookingDetailPage {
  private params = toSignal(inject(ActivatedRoute).paramMap);
  readonly detail = httpResource<{ booking: BookingDto; customerEmail: string; customerPhone: string }>(() => {
    const id = this.params()?.get('id');
    return id ? '/api/customer/bookings/' + encodeURIComponent(id) : undefined;
  });
  readonly statusClass = statusClass;
  readonly statusLabel = statusLabel;

  notFound() {
    const error = this.detail.error();
    return error instanceof HttpErrorResponse && error.status === 404;
  }
}
