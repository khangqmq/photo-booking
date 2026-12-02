import { Component, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter, finalize, map } from 'rxjs';
import { BookingState } from '../../core/booking.state';
import { CustomerAuthService } from '../../core/customer-auth.service';
import { problemMessage } from '../../core/http-utils';

@Component({
  selector: 'app-customer-layout',
  imports: [RouterLink, RouterLinkActive, RouterOutlet],
  templateUrl: './customer-layout.html',
  styleUrl: './customer-layout.css',
})
export class CustomerLayout {
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly booking = inject(BookingState);
  readonly auth = inject(CustomerAuthService);
  readonly signingOut = signal(false);
  readonly error = signal('');
  readonly title = toSignal(
    this.router.events.pipe(
      filter(event => event instanceof NavigationEnd),
      map(() => this.pageTitle()),
    ),
    { initialValue: this.pageTitle() },
  );

  constructor() {
    this.auth.startSession();
  }

  private pageTitle(): string {
    return this.route.snapshot?.firstChild?.title ?? 'Đặt lịch chụp hình';
  }

  logout(): void {
    if (this.signingOut()) return;
    this.error.set('');
    this.signingOut.set(true);
    this.auth.logout().pipe(finalize(() => this.signingOut.set(false))).subscribe({
      next: () => {
        this.booking.confirmed.set(null);
        if (this.router.url.startsWith('/profile') || this.router.url === '/done') {
          void this.router.navigateByUrl('/');
        }
      },
      error: error => this.error.set(problemMessage(error)),
    });
  }
}
