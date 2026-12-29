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

export interface PingRecord {
  latitude: number;
  longitude: number;
  accuracyM: number;
  recordedAt: string;
  receivedAt: string;
}

export interface StoredPosition {
  kind: 'start' | 'report';
  jobId: number;
  jobTitle: string;
  occurredAt: string;
  latitude: number;
  longitude: number;
}

export interface MyData {
  latestPing: PingRecord | null;
  storedPositions: StoredPosition[];
  officeSees: string;
  keptFor: string;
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

  myData(): Observable<MyData> {
    return this.http.get<MyData>(`${this.url}/my-data`);
  }

  ping(request: LocationPingRequest): Observable<void> {
    return this.http.post<void>(`${environment.apiBaseUrl}/api/locations`, request);
  }
}
