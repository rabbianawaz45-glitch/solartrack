import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { JobsApi } from './jobs.api';

describe('JobsApi', () => {
  let api: JobsApi;
  let httpTesting: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [JobsApi, provideHttpClient(), provideHttpClientTesting()]
    });
    api = TestBed.inject(JobsApi);
    httpTesting = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpTesting.verify());

  it('sends a filtered jobs request with only the filter parameter', () => {
    api.list('overdue').subscribe();

    const request = httpTesting.expectOne((req) => req.url.endsWith('/api/jobs'));
    expect(request.request.params.keys()).toEqual(['filter']);
    expect(request.request.params.get('filter')).toBe('overdue');
    request.flush([]);
  });

  it('loads the signed-in technician jobs for the requested local date', () => {
    api.mine('2026-12-30').subscribe();

    const request = httpTesting.expectOne((req) => req.url.endsWith('/api/jobs/mine'));
    expect(request.request.params.get('date')).toBe('2026-12-30');
    request.flush([]);
  });

  it('asks the server to verify a report', () => {
    api.verifyReport(7).subscribe();

    const request = httpTesting.expectOne((req) => req.url.endsWith('/api/jobs/7/report/verify'));
    expect(request.request.method).toBe('GET');
    request.flush({ isValid: true, problems: [] });
  });

  it('creates a follow-up with a POST for the failed job', () => {
    api.followUp(7).subscribe();

    const request = httpTesting.expectOne((req) => req.url.endsWith('/api/jobs/7/follow-up'));
    expect(request.request.method).toBe('POST');
    request.flush({ job: { id: 8 }, warnings: [] });
  });
});
