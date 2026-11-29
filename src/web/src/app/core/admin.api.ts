import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import {
  AdminBookingDto,
  AdminServiceDto,
  AdminServiceRequest,
  TimeOffDto,
  TimeOffRequest,
  TimeOffResult,
  WorkingHourDto,
} from './models/admin.model';

@Injectable({ providedIn: 'root' })
export class AdminApi {
  private http = inject(HttpClient);

  // Gói chụp
  services() {
    return this.http.get<AdminServiceDto[]>('/api/admin/services');
  }
  createService(r: AdminServiceRequest) {
    return this.http.post<AdminServiceDto>('/api/admin/services', r);
  }
  updateService(id: number, r: AdminServiceRequest) {
    return this.http.put<AdminServiceDto>('/api/admin/services/' + id, r);
  }

  // Đơn đặt lịch
  confirmBooking(id: string, version: string) {
    return this.http.post<AdminBookingDto>('/api/admin/bookings/' + id + '/confirm', { version });
  }
  cancelBooking(id: string, version: string, reason: string) {
    return this.http.post<AdminBookingDto>('/api/admin/bookings/' + id + '/cancel', {
      version,
      reason,
    });
  }

  // Giờ làm việc
  workingHours() {
    return this.http.get<WorkingHourDto[]>('/api/admin/working-hours');
  }
  saveWorkingHours(rows: WorkingHourDto[]) {
    return this.http.put<void>('/api/admin/working-hours', rows);
  }

  // Ngày nghỉ
  timeOffs() {
    return this.http.get<TimeOffDto[]>('/api/admin/time-off');
  }
  addTimeOff(r: TimeOffRequest) {
    return this.http.post<TimeOffResult>('/api/admin/time-off', r);
  }
  deleteTimeOff(id: number) {
    return this.http.delete<void>('/api/admin/time-off/' + id);
  }
}