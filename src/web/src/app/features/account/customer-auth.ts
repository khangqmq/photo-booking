import { Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { BookingState } from '../../core/booking.state';
import { CustomerAuthService } from '../../core/customer-auth.service';
import { problemMessage } from '../../core/http-utils';

@Component({
  selector: 'app-customer-auth',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './customer-auth.html',
})
export class CustomerAuth {
  private auth = inject(CustomerAuthService);
  private router = inject(Router);
  private booking = inject(BookingState);
  private route = inject(ActivatedRoute);

  readonly registering = this.route.snapshot.data['register'] === true;
  readonly pending = signal(false);
  readonly error = signal('');
  readonly form = new FormGroup({
    name: new FormControl('', {
      nonNullable: true,
      validators: this.registering ? [Validators.required, Validators.maxLength(100)] : [],
    }),
    phone: new FormControl('', {
      nonNullable: true,
      validators: this.registering ? [Validators.required, Validators.pattern(/^(0|[+]84)[0-9]{9,10}$/)] : [],
    }),
    email: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.email, Validators.maxLength(200)],
    }),
    password: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.minLength(12), Validators.maxLength(128)],
    }),
  });

  submit() {
    if (this.pending()) return;
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.error.set('');
    this.pending.set(true);
    const { name, phone, email, password } = this.form.getRawValue();
    const credentials = this.registering ? { name, phone, email, password } : { email, password };
    this.auth.signIn(this.registering ? 'register' : 'login', credentials)
      .pipe(finalize(() => this.pending.set(false)))
      .subscribe({
        next: () => {
          this.booking.confirmed.set(null);
          const returnTo = this.route.snapshot.queryParamMap.get('returnTo');
          const profileRoute = returnTo === '/profile' || /^\/profile\/bookings\/[a-f0-9-]{36}$/i.test(returnTo ?? '');
          void this.router.navigateByUrl(profileRoute ? returnTo! : '/');
        },
        error: (error) => this.error.set(
          error.status === 429 ? 'Bạn thao tác quá nhanh. Vui lòng thử lại sau.' : problemMessage(error),
        ),
      });
  }
}
