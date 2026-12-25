import { UserRole } from '../../../core/auth/auth.models';

export interface UserAdminDto {
  id: number;
  name: string;
  email: string;
  role: UserRole;
  isActive: boolean;
  createdAt: string;
}

export interface CreateUserRequest {
  name: string;
  email: string;
  password: string;
  role: UserRole;
}

export interface UpdateUserRequest {
  name: string;
  email: string;
  role: UserRole;
}

export interface SetActiveRequest {
  isActive: boolean;
}

export interface ResetPasswordRequest {
  newPassword: string;
}

export interface OpenJobRef {
  id: number;
  title: string;
  status: string;
  jobDate: string;
}

export interface ApiErrorResponse {
  status: number;
  code: string;
  message: string;
  fieldErrors: Array<{ field: string; message: string }>;
  correlationId: string;
  details?: unknown;
}
