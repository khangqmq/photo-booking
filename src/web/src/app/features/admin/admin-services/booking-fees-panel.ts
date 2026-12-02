import { httpResource } from '@angular/common/http';
import { Component, effect, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { finalize } from 'rxjs';
import { AdminApi } from '../../../core/admin.api';
import { problemMessage } from '../../../core/http-utils';
import { BookingFees } from '../../../core/models/booking.model';

@Component({
  selector: 'app-booking-fees-panel',
  imports: [ReactiveFormsModule],
  templateUrl: './booking-fees-panel.html',
})
export class BookingFeesPanel {
  private api = inject(AdminApi);
  readonly fees = httpResource<BookingFees>(() => '/api/booking-fees');
  readonly form = new FormGroup({
    makeupFee: new FormControl<number | null>(null, { validators: [Validators.required, Validators.min(1), Validators.max(999_999_999_999), Validators.pattern(/^\d+$/)] }),
    overtimePer10Minutes: new FormControl<number | null>(null, { validators: [Validators.required, Validators.min(1), Validators.max(999_999_999_999), Validators.pattern(/^\d+$/)] }),
  });
  readonly pending = signal(false);
  readonly message = signal('');
  readonly error = signal('');

  constructor() {
    effect(() => {
      if (this.fees.hasValue()) this.form.reset(this.fees.value());
    });
  }

  save() {
    if (this.pending()) return;
    const { makeupFee, overtimePer10Minutes } = this.form.getRawValue();
    this.error.set('');
    this.message.set('');
    if (this.form.invalid || makeupFee === null || overtimePer10Minutes === null) {
      this.error.set('Nhập mức phí nguyên dương cho makeup và mỗi 10 phút chụp thêm.');
      return;
    }

    this.pending.set(true);
    this.api.updateBookingFees(makeupFee, overtimePer10Minutes)
      .pipe(finalize(() => this.pending.set(false)))
      .subscribe({
        next: (fees) => {
          this.fees.set(fees);
          this.message.set('Đã lưu mức phí chung cho các đơn đặt sau.');
        },
        error: (error) => this.error.set(problemMessage(error)),
      });
  }
}
