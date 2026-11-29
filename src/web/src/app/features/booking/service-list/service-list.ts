import { Component, inject } from '@angular/core';
import { CurrencyPipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { BookingState } from '../../../core/booking.state';
import { ServiceDto } from '../../../core/models/booking.model';

@Component({
  selector: 'app-service-list',
  imports: [CurrencyPipe],
  templateUrl: './service-list.html',
})
export class ServiceList {
  state = inject(BookingState);
  services = httpResource<ServiceDto[]>(() => '/api/services');
}