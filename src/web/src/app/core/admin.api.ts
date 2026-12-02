import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import {
  AdminBookingDto,
  AdminBookingDetail,
  AdminServiceDto,
  AdminServiceRequest,
  TimeOffDto,
  TimeOffRequest,
  TimeOffResult,
  WorkingHourDto,
} from './models/admin.model';
import { BookingFees } from './models/booking.model';
import { GalleryPhoto } from './models/gallery.model';

@Injectable({ providedIn: 'root' })
export class AdminApi {
  private http = inject(HttpClient);

  uploadGalleryPhoto(file: File) {
    return this.http.post<GalleryPhoto>('/api/admin/gallery', file, { params: { name: file.name } });
  }

  deleteGalleryPhoto(id: number) {
    return this.http.delete<void>(`/api/admin/gallery/${id}`);
  }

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
  updateBooking(id: string, version: string, studioNote: string, actualEndUtc: string | null) {
    return this.http.put<AdminBookingDetail>('/api/admin/bookings/' + id, { version, studioNote, actualEndUtc });
  }

  updateBookingFees(makeupFee: number, overtimePer10Minutes: number) {
    return this.http.put<BookingFees>('/api/admin/booking-fees', { makeupFee, overtimePer10Minutes });
  }

  confirmBooking(id: string, version: string) {
    return this.http.post<AdminBookingDto>('/api/admin/bookings/' + id + '/confirm', { version });
  }
  completeBooking(id: string, version: string) {
    return this.http.post<AdminBookingDto>('/api/admin/bookings/' + id + '/complete', { version });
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
