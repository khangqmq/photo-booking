import { Component, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { switchMap } from 'rxjs';
import { AuthService } from '../../../core/auth.service';

@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './login.html',
})
export class Login {
  private auth = inject(AuthService);
  private router = inject(Router);

  submitting = signal(false);
  readonly passwordVisible = signal(false);
  error = signal<string | null>(null);

  form = new FormGroup({
    email: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.email],
    }),
    password: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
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
    const v = this.form.getRawValue();
    this.submitting.set(true);
    this.error.set(null);

    this.auth
      .login(v.email, v.password)
      .pipe(switchMap(() => this.auth.me()))
      .subscribe({
        next: () => this.router.navigate(['/admin']),
        error: (e: HttpErrorResponse) => {
          this.submitting.set(false);
          if (e.url?.includes('/auth/login') && e.status === 401) {
            this.error.set('Sai email hoặc mật khẩu, hoặc tài khoản đang bị khóa tạm vì nhập sai nhiều lần.');
          } else if (e.status === 401) {
            this.error.set('Đăng nhập được nhưng trình duyệt không giữ được phiên. Kiểm tra cấu hình cookie (xem hướng dẫn A3).');
          } else {
            this.error.set('Có lỗi xảy ra, vui lòng thử lại.');
          }
        },
      });
  }
}
