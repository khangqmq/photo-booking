import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, input } from '@angular/core';
import { BookingPricing } from '../../core/models/booking.model';

@Component({
  selector: 'app-booking-pricing',
  imports: [CurrencyPipe, DatePipe],
  templateUrl: './booking-pricing.html',
})
export class BookingPricingSummary {
  readonly pricing = input.required<BookingPricing>();
}
