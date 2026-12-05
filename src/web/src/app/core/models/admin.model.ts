import { BookingPricing } from './booking.model';

export interface RevenueDay {
  date: string;
  revenue: number;
  completedCount: number;
  unpricedCount: number;
}

export interface RevenueReport {
  totalRevenue: number;
  completedCount: number;
  unpricedCount: number;
  daily: RevenueDay[];
}

export interface AdminServiceDto {
  id: number;
  name: string;
  description: string;
  durationMinutes: number;
  price: number;
  isActive: boolean;
}

export interface AdminServiceRequest {
  name: string;
  description: string;
  durationMinutes: number;
  price: number;
  isActive: boolean;
}

export interface AdminBookingDto {
  id: string;
  serviceName: string;
  startUtc: string;
  endUtc: string;
  status: string;
  customerName: string;
  customerEmail: string;
  customerPhone: string;
  note: string | null;
  version: string;
}

export interface AdminBookingDetail {
  booking: AdminBookingDto;
  studioNote: string | null;
  pricing: BookingPricing;
}

export interface WorkingHourDto {
  day: number;     // 0 = Chủ nhật, 1 = Thứ hai, ...
  start: string;   // HH:mm
  end: string;
}

export interface TimeOffDto {
  id: number;
  fromDate: string;  // yyyy-MM-dd
  toDate: string;
  reason: string;
}

export interface TimeOffRequest {
  fromDate: string;
  toDate: string;
  reason: string;
}

export interface TimeOffResult {
  timeOff: TimeOffDto;
  conflicts: AdminBookingDto[];
}
