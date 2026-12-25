export interface CustomerDto {
  id: number;
  name: string;
  phone: string;
  email: string;
  siteCount: number;
}

export interface CustomerRequest {
  name: string;
  phone: string;
  email: string;
}

export interface SiteDto {
  id: number;
  customerId: number;
  customerName: string;
  address: string;
  latitude: number;
  longitude: number;
}

export interface SiteRequest {
  customerId: number;
  address: string;
  latitude: number;
  longitude: number;
}

export interface FieldError {
  field: string;
  message: string;
}

export interface ApiErrorResponse {
  status: number;
  code: string;
  message: string;
  fieldErrors: FieldError[];
  correlationId: string;
  details?: unknown;
}
