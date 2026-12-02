import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { switchMap } from 'rxjs';
import { AuthService } from './auth.service';
import {
  ServiceDto,
  BookingDto,
  CreateBookingRequest,
} from './models/booking.model';

@Injectable({
  providedIn: 'root',
})
export class BookingApi {
  private http = inject(HttpClient);
  private auth = inject(AuthService);

  // Lấy danh sách gói chụp
  services() {
    return this.http.get<ServiceDto[]>('/api/services');
  }

  // Tạo booking
  create(req: CreateBookingRequest) {
    return this.auth.csrf().pipe(switchMap(() => this.http.post<BookingDto>('/api/bookings', req)));
  }

  // Hủy booking bằng link quản lý
  cancel(token: string) {
    return this.http.post<void>('/api/bookings/manage/' + token + '/cancel', {});
  }
}
