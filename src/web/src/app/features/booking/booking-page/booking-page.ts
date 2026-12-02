import { Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { BookingState } from '../../../core/booking.state';
import { CustomerAuthService } from '../../../core/customer-auth.service';
import { ServiceList } from '../service-list/service-list';
import { SlotPicker } from '../slot-picker/slot-picker';
import { CustomerForm } from '../customer-form/customer-form';

@Component({
  selector: 'app-booking-page',
  imports: [ServiceList, SlotPicker, CustomerForm, RouterLink],
  templateUrl: './booking-page.html',
})
export class BookingPage {
  state = inject(BookingState);
  private auth = inject(CustomerAuthService);

  readonly session = this.auth.session;
  readonly email = computed(() => this.auth.customer()?.email ?? null);
}
