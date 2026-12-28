import { TestBed } from '@angular/core/testing';
import { HttpClient, HttpErrorResponse, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router } from '@angular/router';
import { AuthService } from '../auth/auth.service';
import { authInterceptor } from './auth.interceptor';

describe('authInterceptor loading time limit', () => {
  let http: HttpClient;
  let httpTesting: HttpTestingController;

  beforeEach(() => {
    jasmine.clock().install();
    jasmine.clock().mockDate();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: { token: () => null, logout: () => {} } },
        { provide: Router, useValue: {} }
      ]
    });
    http = TestBed.inject(HttpClient);
    httpTesting = TestBed.inject(HttpTestingController);
  });

  afterEach(() => jasmine.clock().uninstall());

  it('fails a page load after 30 seconds with a readable message', () => {
    let failure: HttpErrorResponse | undefined;
    http.get('/api/jobs').subscribe({ error: (error) => (failure = error) });
    const request = httpTesting.expectOne('/api/jobs');

    jasmine.clock().tick(30_001);

    expect(request.cancelled).toBeTrue();
    expect(failure?.error.message).toContain('took too long');
  });

  it('does not put a time limit on a save', () => {
    let failed = false;
    http.post('/api/jobs', {}).subscribe({ error: () => (failed = true) });
    const request = httpTesting.expectOne('/api/jobs');

    jasmine.clock().tick(60_000);

    expect(failed).toBeFalse();
    expect(request.cancelled).toBeFalse();
    request.flush({});
  });
});
