import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../../environments/environment';

export interface DutyState {
  isOnDuty: boolean;
  sessionId: number | null;
  startedAt: string | null;
  expiresAt: string | null;
  openJobsToday: number;
}

export interface LocationPingRequest {
  latitude: number;
  longitude: number;
  accuracyM: number;
  recordedAt: string;
}

@Injectable({ providedIn: 'root' })
export class DutyApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiBaseUrl}/api/duty`;

  current(): Observable<DutyState> {
    return this.http.get<DutyState>(`${this.url}/current`);
  }

  start(): Observable<DutyState> {
    return this.http.post<DutyState>(`${this.url}/start`, {});
  }

  ping(request: LocationPingRequest): Observable<void> {
    return this.http.post<void>(`${environment.apiBaseUrl}/api/locations`, request);
  }
}
