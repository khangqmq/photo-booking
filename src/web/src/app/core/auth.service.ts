import { Injectable, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { tap } from 'rxjs';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private http = inject(HttpClient);

  readonly email = signal<string | null>(null);

  login(email: string, password: string) {
    return this.http.post<void>('/api/auth/login', { email, password });
  }

  // Dùng cho guard và để lấy email đang đăng nhập
  me() {
    return this.http
      .get<{ email: string }>('/api/auth/me')
      .pipe(tap((m) => this.email.set(m.email)));
  }

  logout() {
    return this.http
      .post<void>('/api/auth/logout', {})
      .pipe(tap(() => this.email.set(null)));
  }
}