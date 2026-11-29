import { Component, inject } from '@angular/core';
import { BookingState } from '../../../core/booking.state';
import { ServiceList } from '../service-list/service-list';
import { SlotPicker } from '../slot-picker/slot-picker';
import { CustomerForm } from '../customer-form/customer-form';

@Component({
  selector: 'app-booking-page',
  imports: [ServiceList, SlotPicker, CustomerForm],
  templateUrl: './booking-page.html',
})
export class BookingPage {
  state = inject(BookingState);
}