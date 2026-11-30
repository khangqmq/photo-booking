import {
  Injectable,
  inject,
  signal,
} from '@angular/core';

import { HttpClient } from '@angular/common/http';

import {
  switchMap,
  tap,
} from 'rxjs';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private http = inject(HttpClient);

  readonly email = signal<string | null>(null);

  // Lấy CSRF token mới.
  csrf() {
    return this.http.get<void>('/api/auth/csrf');
  }

  // Đăng nhập.
  login(email: string, password: string) {
    return this.csrf().pipe(
      switchMap(() =>
        this.http.post<void>(
          '/api/auth/login',
          { email, password }
        )
      ),

      // Sau đăng nhập cần cấp token mới
      // cho danh tính Admin.
      switchMap(() => this.csrf())
    );
  }

  // Lấy thông tin Admin hiện tại.
  me() {
    return this.http
      .get<{ email: string }>('/api/auth/me')
      .pipe(
        tap((result) =>
          this.email.set(result.email)
        )
      );
  }

  // Đăng xuất.
  logout() {
    return this.csrf().pipe(
      switchMap(() =>
        this.http.post<void>(
          '/api/auth/logout',
          {}
        )
      ),

      tap(() => this.email.set(null))
    );
  }
}