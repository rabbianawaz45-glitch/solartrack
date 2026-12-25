import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../../environments/environment';
import { AssignJobRequest, JobDto, JobSaveResponse, TechnicianDto } from '../../jobs/models/job.models';

@Injectable({ providedIn: 'root' })
export class PlanningApi {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = `${environment.apiBaseUrl}/api`;

  jobs(from: string, to: string): Observable<JobDto[]> {
    const params = new HttpParams().set('from', from).set('to', to);
    return this.http.get<JobDto[]>(`${this.apiUrl}/jobs`, { params });
  }

  technicians(): Observable<TechnicianDto[]> {
    return this.http.get<TechnicianDto[]>(`${this.apiUrl}/technicians`);
  }

  assign(jobId: number, request: AssignJobRequest): Observable<JobSaveResponse> {
    return this.http.post<JobSaveResponse>(`${this.apiUrl}/jobs/${jobId}/assign`, request);
  }
}
