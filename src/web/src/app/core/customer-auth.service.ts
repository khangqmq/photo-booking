import { HttpClient, httpResource } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { switchMap, tap } from 'rxjs';
import { AuthService } from './auth.service';
import { CustomerProfile, UpdateCustomerProfile } from './models/customer-profile.model';

@Injectable({ providedIn: 'root' })
export class CustomerAuthService {
  private http = inject(HttpClient);
  private auth = inject(AuthService);
  private readonly sessionStarted = signal(false);
  readonly session = httpResource<CustomerProfile>(() => this.sessionStarted() ? '/api/customer/session' : undefined);
  readonly customer = computed(() => this.session.hasValue() ? this.session.value() : null);

  startSession() {
    this.sessionStarted.set(true);
  }

  profile() {
    return this.http.get<CustomerProfile>('/api/customer/session').pipe(
      tap(profile => this.session.set(profile)),
    );
  }

  updateProfile(request: UpdateCustomerProfile) {
    return this.auth.csrf().pipe(
      switchMap(() => this.http.put<CustomerProfile>('/api/customer/profile', request)),
      tap(profile => this.session.set(profile)),
    );
  }

  signIn(action: 'login' | 'register', credentials: { email: string; password: string; name?: string; phone?: string }) {
    return this.auth.csrf().pipe(
      switchMap(() => this.http.post<void>('/api/customer/' + action, credentials)),
      tap(() => this.session.reload()),
    );
  }

  logout() {
    return this.auth.csrf().pipe(
      switchMap(() => this.http.post<void>('/api/customer/logout', {})),
      tap(() => this.session.set({ name: null, email: null, phone: null })),
    );
  }
}
