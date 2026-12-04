import { HttpErrorResponse } from '@angular/common/http';

export interface ApiEnvelope<T> {
  success: boolean;
  data: T;
  error: { code: string; message: string } | null;
}

export interface UserProfile {
  id: string;
  tenantId: string;
  fullName: string;
  email: string;
  businessName: string;
  currencyCode: string;
  timeZone: string;
  permissions: string[];
  roles?: string[];
}

export interface StaffMember {
  id: string;
  fullName: string;
  email: string;
  role: string;
  status: string;
}

export interface AuthSession {
  accessToken: string;
  refreshToken: string;
  accessTokenExpiresAt: string;
  user: UserProfile;
}

export interface ProductSummary {
  id: string;
  sku: string;
  name: string;
  description?: string;
  categoryName?: string;
  sellingPrice: number;
  costPrice: number;
  taxRatePercent: number;
  taxInclusive: boolean;
  trackStock: boolean;
  status: string;
  onHand: number;
  barcodes: string[];
}

export interface PageResult<T> {
  items: T[];
  total: number;
  page: number;
  pageSize: number;
}

export interface CurrentRegister {
  register: { id: string; name: string; code: string; branchName: string };
  openSession: { id: string; openingAmount: number; openedAt: string } | null;
}

export interface Receipt {
  saleId: string;
  invoiceNumber: string;
  currencyCode: string;
  businessName: string;
  businessPhone?: string;
  taxId?: string;
  branchName: string;
  customerName?: string;
  subtotal: number;
  discountTotal: number;
  taxTotal: number;
  grandTotal: number;
  tendered: number;
  changeDue: number;
  issuedAt: string;
  lines: { sku: string; name: string; quantity: number; unitPrice: number; lineTotal: number }[];
  taxes: { ratePercent: number; taxableAmount: number; taxAmount: number }[];
}

export function apiMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    return error.error?.error?.message ?? error.message;
  }
  return error instanceof Error ? error.message : 'The request failed.';
}

export function money(amount: number, currency = 'LKR'): string {
  return new Intl.NumberFormat('en-LK', { style: 'currency', currency, maximumFractionDigits: currency === 'JPY' ? 0 : 2 }).format(amount);
}
