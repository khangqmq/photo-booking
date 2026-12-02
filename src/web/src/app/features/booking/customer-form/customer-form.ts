import { Component, computed, inject, input, signal, ViewChild } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { HttpErrorResponse, httpResource } from '@angular/common/http';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { BookingApi } from '../../../core/booking.api';
import { BookingState } from '../../../core/booking.state';
import { BookingQuote } from '../../../core/models/booking.model';
import { problemMessage } from '../../../core/http-utils';
import { TurnstileWidget } from '../../../shared/turnstile/turnstile';

@Component({
  selector: 'app-customer-form',
  imports: [ReactiveFormsModule, CurrencyPipe, DatePipe, TurnstileWidget],
  templateUrl: './customer-form.html',
})
export class CustomerForm {
  readonly email = input.required<string>();
  turnstileToken = signal('');

  @ViewChild(TurnstileWidget)
  turnstile?: TurnstileWidget;
  state = inject(BookingState);
  private api = inject(BookingApi);
  private router = inject(Router);

  submitting = signal(false);
  error = signal<string | null>(null);
  readonly quote = httpResource<BookingQuote>(() => {
    const service = this.state.service();
    return service ? `/api/bookings/quote?serviceId=${service.id}` : undefined;
  });

  form = new FormGroup({
    customerName: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.maxLength(100)],
    }),
    customerPhone: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.pattern(/^(0|[+]84)[0-9]{9,10}$/)],
    }),
    note: new FormControl('', { nonNullable: true }),
    makeup: new FormControl(false, { nonNullable: true }),
  });
  readonly makeup = toSignal(this.form.controls.makeup.valueChanges, { initialValue: false });
  readonly subtotal = computed(() => {
    const quote = this.quote.value();
    return quote ? quote.basePrice - (quote.loyaltyDiscount ?? 0) + (this.makeup() ? quote.makeupFee ?? 0 : 0) : 0;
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
    if (!this.state.ready() || !this.quote.hasValue()) {
      return;
    }
    const quote = this.quote.value();
    if (quote.turnstileRequired && !this.turnstileToken()) {
      this.error.set(
        'Vui lòng hoàn thành xác minh CAPTCHA. Nếu CAPTCHA không tải, hãy tải lại trang rồi thử lại.'
      );
      return;
    }

    const v = this.form.getRawValue();
    const service = this.state.service()!;
    this.submitting.set(true);
    this.error.set(null);

    this.api.create({
        serviceId: service.id,
        startUtc: this.state.slot()!,
        customerName: v.customerName,
        customerPhone: v.customerPhone,
        note: v.note || null,
        turnstileToken: this.turnstileToken(),
        makeup: v.makeup,
        expectedTotal: this.subtotal(),
        expectedOvertimePer10Minutes: quote.overtimePer10Minutes,
      })
      .subscribe({
        next: (booking) => {
          this.state.confirmed.set(booking);
          this.router.navigate(['/done']);
        },
        error: (e: HttpErrorResponse) => {
          this.submitting.set(false);
          this.turnstile?.reset();

          if (e.status === 401 || e.status === 403) {
            this.router.navigate(['/account/login']);
          } else if (e.status === 409) {
            // Có người vừa đặt trước: bỏ giờ đã chọn và tải lại danh sách
            this.error.set('Khung giờ vừa được người khác đặt, vui lòng chọn giờ khác.');
            this.state.slot.set(null);
            this.state.slots.reload();
          } else if (e.status === 400) {
            this.error.set(problemMessage(e, 'Thông tin chưa hợp lệ, vui lòng kiểm tra lại.'));
          } else if (e.status === 429) {
            this.error.set('Bạn thao tác quá nhanh, vui lòng đợi một phút rồi thử lại.');
          } else {
            this.error.set('Có lỗi xảy ra, vui lòng thử lại sau.');
          }
        },
      });
  }
}
