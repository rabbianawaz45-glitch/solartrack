import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../../environments/environment';
import { CustomerDto, CustomerRequest, SiteDto, SiteRequest } from '../models/catalog.models';

@Injectable({ providedIn: 'root' })
export class CustomersSitesApi {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = `${environment.apiBaseUrl}/api`;

  getCustomers(search?: string): Observable<CustomerDto[]> {
    let params = new HttpParams();
    if (search) params = params.set('search', search);
    return this.http.get<CustomerDto[]>(`${this.apiUrl}/customers`, { params });
  }

  createCustomer(request: CustomerRequest): Observable<CustomerDto> {
    return this.http.post<CustomerDto>(`${this.apiUrl}/customers`, request);
  }

  updateCustomer(id: number, request: CustomerRequest): Observable<CustomerDto> {
    return this.http.put<CustomerDto>(`${this.apiUrl}/customers/${id}`, request);
  }

  deleteCustomer(id: number): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/customers/${id}`);
  }

  getSites(customerId?: number, search?: string): Observable<SiteDto[]> {
    let params = new HttpParams();
    if (customerId !== undefined) params = params.set('customerId', customerId);
    if (search) params = params.set('search', search);
    return this.http.get<SiteDto[]>(`${this.apiUrl}/sites`, { params });
  }

  createSite(request: SiteRequest): Observable<SiteDto> {
    return this.http.post<SiteDto>(`${this.apiUrl}/sites`, request);
  }

  updateSite(id: number, request: SiteRequest): Observable<SiteDto> {
    return this.http.put<SiteDto>(`${this.apiUrl}/sites/${id}`, request);
  }

  deleteSite(id: number): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/sites/${id}`);
  }
}
