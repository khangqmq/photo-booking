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
  customerPhone: string;
  note: string | null;
  turnstileToken: string;
  makeup: boolean;
  expectedTotal: number;
  expectedOvertimePer10Minutes: number | null;
}

export interface BookingFees {
  makeupFee: number | null;
  overtimePer10Minutes: number | null;
  turnstileRequired?: boolean;
}

export interface BookingQuote extends BookingFees {
  basePrice: number;
  loyaltyDiscount: number | null;
  turnstileRequired: boolean;
}

export interface BookingPricing extends BookingFees {
  basePrice: number | null;
  loyaltyDiscount?: number | null;
  actualEndUtc: string | null;
  overtimeMinutes: number;
  overtimeBlocks: number;
  overtimeFee: number | null;
  total: number | null;
}

export interface BookingDto {
  id: string;
  serviceName: string;
  startUtc: string;
  endUtc: string;
  status: string;
  customerName: string;
  manageToken?: string;
  note?: string | null;
  studioNote?: string | null;
  pricing?: BookingPricing;
}
