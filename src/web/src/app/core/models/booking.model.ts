export interface ServiceDto {
  id: number;
  name: string;
  description: string;
  durationMinutes: number;
  price: number;
}

export interface CreateBookingRequest {
  serviceId: number;
  startUtc: string;
  customerName: string;
  customerEmail: string;
  customerPhone: string;
  note: string | null;
  turnstileToken: string;
}

export interface BookingDto {
  id: string;
  serviceName: string;
  startUtc: string;
  endUtc: string;
  status: string;
  customerName: string;
  customerEmail: string;
  manageToken?: string;
}