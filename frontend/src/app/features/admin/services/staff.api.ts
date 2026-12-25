import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../../environments/environment';
import {
  CreateUserRequest,
  ResetPasswordRequest,
  SetActiveRequest,
  UpdateUserRequest,
  UserAdminDto
} from '../models/staff.models';

@Injectable({ providedIn: 'root' })
export class StaffApi {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = `${environment.apiBaseUrl}/api/users`;

  list(): Observable<UserAdminDto[]> {
    return this.http.get<UserAdminDto[]>(this.apiUrl);
  }

  create(request: CreateUserRequest): Observable<UserAdminDto> {
    return this.http.post<UserAdminDto>(this.apiUrl, request);
  }

  update(id: number, request: UpdateUserRequest): Observable<UserAdminDto> {
    return this.http.put<UserAdminDto>(`${this.apiUrl}/${id}`, request);
  }

  setActive(id: number, request: SetActiveRequest): Observable<UserAdminDto> {
    return this.http.patch<UserAdminDto>(`${this.apiUrl}/${id}/active`, request);
  }

  resetPassword(id: number, request: ResetPasswordRequest): Observable<void> {
    return this.http.post<void>(`${this.apiUrl}/${id}/reset-password`, request);
  }
}
