export interface CustomerProfile {
  name: string | null;
  email: string | null;
  phone: string | null;
}

export interface UpdateCustomerProfile {
  name: string;
  email: string;
  phone: string;
  currentPassword?: string;
}
