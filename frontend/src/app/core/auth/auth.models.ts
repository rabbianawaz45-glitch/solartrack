export type UserRole = 'administrator' | 'planner' | 'field_staff';

export interface LoginRequest {
  email: string;
  password: string;
}

export interface UserDto {
  id: number;
  name: string;
  email: string;
  role: UserRole;
}

export interface LoginResponse {
  token: string;
  expiresAtUtc: string;
  user: UserDto;
  landingPath: string;
}

export interface ApiFieldError {
  field: string;
  message: string;
}

export interface ApiErrorResponse {
  status: number;
  code: string;
  message: string;
  fieldErrors: ApiFieldError[];
  correlationId: string;
  details?: unknown;
}
