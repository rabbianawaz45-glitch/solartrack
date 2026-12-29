import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../../environments/environment';
import {
  AssignJobRequest,
  ChecklistItemDto,
  CreateJobRequest,
  FailJobRequest,
  HistoryEntryDto,
  JobDto,
  JobSaveResponse,
  JobTypeDto,
  ReportDto,
  ReportVerificationDto,
  TechnicianDto,
  UpdateJobRequest
} from '../models/job.models';

@Injectable({ providedIn: 'root' })
export class JobsApi {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = `${environment.apiBaseUrl}/api`;
  private readonly jobsUrl = `${this.apiUrl}/jobs`;

  list(filter?: string): Observable<JobDto[]> {
    let params = new HttpParams();
    if (filter) params = params.set('filter', filter);
    return this.http.get<JobDto[]>(this.jobsUrl, { params });
  }

  mine(date?: string): Observable<JobDto[]> {
    let params = new HttpParams();
    if (date) params = params.set('date', date);
    return this.http.get<JobDto[]>(`${this.jobsUrl}/mine`, { params });
  }

  get(id: number): Observable<JobDto> {
    return this.http.get<JobDto>(`${this.jobsUrl}/${id}`);
  }

  history(id: number): Observable<HistoryEntryDto[]> {
    return this.http.get<HistoryEntryDto[]>(`${this.jobsUrl}/${id}/history`);
  }

  create(request: CreateJobRequest): Observable<JobSaveResponse> {
    return this.http.post<JobSaveResponse>(this.jobsUrl, request);
  }

  update(id: number, request: UpdateJobRequest): Observable<JobSaveResponse> {
    return this.http.put<JobSaveResponse>(`${this.jobsUrl}/${id}`, request);
  }

  assign(id: number, request: AssignJobRequest): Observable<JobSaveResponse> {
    return this.http.post<JobSaveResponse>(`${this.jobsUrl}/${id}/assign`, request);
  }

  remove(id: number, version: number): Observable<void> {
    const params = new HttpParams().set('version', version);
    return this.http.delete<void>(`${this.jobsUrl}/${id}`, { params });
  }

  fail(id: number, request: FailJobRequest): Observable<JobDto> {
    return this.http.post<JobDto>(`${this.jobsUrl}/${id}/fail`, request);
  }

  checklist(jobTypeId: number): Observable<ChecklistItemDto[]> {
    return this.http.get<ChecklistItemDto[]>(`${this.apiUrl}/jobtypes/${jobTypeId}/checklist`);
  }

  report(id: number): Observable<ReportDto> {
    return this.http.get<ReportDto>(`${this.jobsUrl}/${id}/report`);
  }

  verifyReport(id: number): Observable<ReportVerificationDto> {
    return this.http.get<ReportVerificationDto>(`${this.jobsUrl}/${id}/report/verify`);
  }

  followUp(id: number): Observable<JobSaveResponse> {
    return this.http.post<JobSaveResponse>(`${this.jobsUrl}/${id}/follow-up`, {});
  }

  photo(id: number, photoId: number): Observable<Blob> {
    return this.http.get(`${this.jobsUrl}/${id}/photos/${photoId}`, { responseType: 'blob' });
  }

  signature(id: number): Observable<Blob> {
    return this.http.get(`${this.jobsUrl}/${id}/signature`, { responseType: 'blob' });
  }

  jobTypes(): Observable<JobTypeDto[]> {
    return this.http.get<JobTypeDto[]>(`${this.apiUrl}/jobtypes`);
  }

  technicians(): Observable<TechnicianDto[]> {
    return this.http.get<TechnicianDto[]>(`${this.apiUrl}/technicians`);
  }
}
