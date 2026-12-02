import { DatePipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { statusClass, statusLabel } from '../../core/booking-status';
import { CustomerAuthService } from '../../core/customer-auth.service';
import { problemMessage } from '../../core/http-utils';
import { BookingDto } from '../../core/models/booking.model';
import { CustomerProfile } from '../../core/models/customer-profile.model';

@Component({
  selector: 'app-customer-profile',
  imports: [DatePipe, ReactiveFormsModule, RouterLink],
  templateUrl: './customer-profile.html',
})
export class CustomerProfilePage {
  private auth = inject(CustomerAuthService);
  private profile = signal(inject(ActivatedRoute).snapshot.data['profile'] as CustomerProfile);
  readonly pending = signal(false);
  readonly error = signal('');
  readonly saved = signal(false);
  readonly form = new FormGroup({
    name: new FormControl(this.profile().name ?? '', {
      nonNullable: true,
      validators: [Validators.required, Validators.maxLength(100)],
    }),
    email: new FormControl(this.profile().email ?? '', {
      nonNullable: true,
      validators: [Validators.required, Validators.email, Validators.maxLength(200)],
    }),
    phone: new FormControl(this.profile().phone ?? '', {
      nonNullable: true,
      validators: [Validators.required, Validators.pattern(/^(0|[+]84)[0-9]{9,10}$/)],
    }),
    currentPassword: new FormControl('', { nonNullable: true }),
  });
  private email = toSignal(this.form.controls.email.valueChanges, { initialValue: this.form.controls.email.value });
  readonly emailChanged = computed(() => this.email().trim().toLowerCase() !== this.profile().email?.toLowerCase());
  readonly bookings = httpResource<BookingDto[]>(() => '/api/customer/bookings');
  readonly statusClass = statusClass;
  readonly statusLabel = statusLabel;

  save() {
    if (this.pending()) return;
    this.error.set('');
    this.saved.set(false);
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const { name, email, phone, currentPassword } = this.form.getRawValue();
    const changeEmail = this.emailChanged();
    if (changeEmail && !currentPassword.length) {
      this.error.set('Nhập mật khẩu hiện tại để đổi email.');
      return;
    }

    this.pending.set(true);
    this.auth.updateProfile({ name, email, phone, currentPassword: changeEmail ? currentPassword : undefined })
      .pipe(finalize(() => this.pending.set(false)))
      .subscribe({
        next: (profile) => {
          this.profile.set(profile);
          this.form.reset({
            name: profile.name ?? '', email: profile.email ?? '', phone: profile.phone ?? '', currentPassword: '',
          });
          this.saved.set(true);
        },
        error: (error) => this.error.set(
          error.status === 429 ? 'Bạn thao tác quá nhanh. Vui lòng thử lại sau.' : problemMessage(error),
        ),
      });
  }
}
