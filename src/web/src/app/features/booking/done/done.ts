import { Component, inject } from '@angular/core';
import { DatePipe } from '@angular/common';
import { Router, RouterLink } from '@angular/router';
import { BookingState } from '../../../core/booking.state';
import { BookingPricingSummary } from '../../../shared/booking-pricing/booking-pricing';

@Component({
  selector: 'app-done',
  imports: [DatePipe, RouterLink, BookingPricingSummary],
  templateUrl: './done.html',
})
export class Done {
  state = inject(BookingState);
  private router = inject(Router);

  newBooking() {
    this.state.reset();
    this.router.navigate(['/']);
  }
}
