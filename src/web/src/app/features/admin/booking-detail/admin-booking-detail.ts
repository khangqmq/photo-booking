import { DatePipe, formatDate } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { Component, effect, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { finalize, map, Observable, tap } from 'rxjs';
import { AdminApi } from '../../../core/admin.api';
import { statusLabel } from '../../../core/booking-status';
import { problemMessage } from '../../../core/http-utils';
import { AdminBookingDetail } from '../../../core/models/admin.model';
import { BookingPricingSummary } from '../../../shared/booking-pricing/booking-pricing';

@Component({
  selector: 'app-admin-booking-detail',
  imports: [DatePipe, RouterLink, ReactiveFormsModule, BookingPricingSummary],
  templateUrl: './admin-booking-detail.html',
})
export class AdminBookingDetailPage {
  private params = toSignal(inject(ActivatedRoute).paramMap);
  private api = inject(AdminApi);
  readonly detail = httpResource<AdminBookingDetail>(() => {
    const id = this.params()?.get('id');
    return id ? '/api/admin/bookings/' + encodeURIComponent(id) : undefined;
  });
  readonly statusLabel = statusLabel;
  readonly pending = signal(false);
  readonly message = signal('');
  readonly error = signal('');
  readonly form = new FormGroup({
    studioNote: new FormControl('', { nonNullable: true, validators: [Validators.maxLength(1000)] }),
    actualEnd: new FormControl('', {
      nonNullable: true,
      validators: [Validators.pattern(/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}$/)],
    }),
  });

  constructor() {
    let loadedId: string | undefined;
    effect(() => {
      if (this.detail.hasValue()) {
        const detail = this.detail.value();
        if (loadedId !== detail.booking.id) {
          loadedId = detail.booking.id;
          this.resetForm(detail);
        }
      }
    });
  }

  complete() {
    if (this.pending() || !this.detail.hasValue()) return;
    const detail = this.detail.value();
    if (detail.booking.status !== 'Confirmed') return;
    const { id, version } = detail.booking;
    this.persist(
      this.api.completeBooking(id, version).pipe(map((booking) => ({ ...detail, booking }))),
      'Đơn đã hoàn thành. Bạn có thể nhập giờ kết thúc thực tế.',
    );
  }

  save() {
    if (this.pending() || !this.detail.hasValue()) return;
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const { id, version, status } = this.detail.value().booking;
    const { studioNote, actualEnd } = this.form.getRawValue();
    const end = status === 'Completed' && actualEnd ? new Date(actualEnd + '+07:00') : null;
    if (end && Number.isNaN(end.getTime())) {
      this.message.set('');
      this.error.set('Ngày giờ kết thúc không hợp lệ.');
      return;
    }
    this.persist(
      this.api.updateBooking(id, version, studioNote, end?.toISOString() ?? null)
        .pipe(tap((detail) => this.resetForm(detail))),
      'Đã lưu chi tiết đơn.',
    );
  }

  private resetForm(detail: AdminBookingDetail) {
    const end = detail.pricing.actualEndUtc;
    this.form.reset({
      studioNote: detail.studioNote ?? '',
      actualEnd: end ? formatDate(end, "yyyy-MM-dd'T'HH:mm", 'en-US', '+0700') : '',
    });
  }

  private persist(request: Observable<AdminBookingDetail>, message: string) {
    this.error.set('');
    this.message.set('');
    this.pending.set(true);
    request.pipe(finalize(() => this.pending.set(false)))
      .subscribe({
        next: (detail) => {
          this.detail.set(detail);
          this.message.set(message);
        },
        error: (error) => this.error.set(problemMessage(error)),
      });
  }
}
