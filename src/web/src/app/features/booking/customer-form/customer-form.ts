import { Component, inject, signal, ViewChild } from '@angular/core';
import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { BookingApi } from '../../../core/booking.api';
import { BookingState } from '../../../core/booking.state';
import { TurnstileWidget } from '../../../shared/turnstile/turnstile';

@Component({
  selector: 'app-customer-form',
  imports: [ReactiveFormsModule, DatePipe, TurnstileWidget],
  templateUrl: './customer-form.html',
})
export class CustomerForm {
  turnstileToken = signal('');

  @ViewChild(TurnstileWidget)
  turnstile?: TurnstileWidget;
  state = inject(BookingState);
  private api = inject(BookingApi);
  private router = inject(Router);

  submitting = signal(false);
  error = signal<string | null>(null);

  form = new FormGroup({
    customerName: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.maxLength(100)],
    }),
    customerEmail: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.email],
    }),
    customerPhone: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.pattern(/^(0|[+]84)[0-9]{9,10}$/)],
    }),
    note: new FormControl('', { nonNullable: true }),
  });

  invalid(name: string): boolean {
    const c = this.form.get(name);
    return !!c && c.invalid && (c.touched || c.dirty);
  }

  submit() {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    if (!this.state.ready()) {
      return;
    }
    if (!this.turnstileToken()) {
      this.error.set(
        'Vui lòng hoàn thành xác minh CAPTCHA.'
      );
      return;
    }

    const v = this.form.getRawValue();
    this.submitting.set(true);
    this.error.set(null);

    this.api.create({
        serviceId: this.state.service()!.id,
        startUtc: this.state.slot()!,
        customerName: v.customerName,
        customerEmail: v.customerEmail,
        customerPhone: v.customerPhone,
        note: v.note || null,
        turnstileToken: this.turnstileToken(),
      })
      .subscribe({
        next: (booking) => {
          this.state.confirmed.set(booking);
          this.router.navigate(['/done']);
        },
        error: (e: HttpErrorResponse) => {
          this.submitting.set(false);
          this.turnstile?.reset();

          if (e.status === 409) {
            // Có người vừa đặt trước: bỏ giờ đã chọn và tải lại danh sách
            this.error.set('Khung giờ vừa được người khác đặt, vui lòng chọn giờ khác.');
            this.state.slot.set(null);
            this.state.slots.reload();
          } else if (e.status === 400) {
            this.error.set('Thông tin chưa hợp lệ, vui lòng kiểm tra lại.');
          } else if (e.status === 429) {
            this.error.set('Bạn thao tác quá nhanh, vui lòng đợi một phút rồi thử lại.');
          } else {
            this.error.set('Có lỗi xảy ra, vui lòng thử lại sau.');
          }
        },
      });
  }
}