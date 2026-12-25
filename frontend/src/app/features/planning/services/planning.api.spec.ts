import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { PlanningApi } from './planning.api';

describe('PlanningApi', () => {
  let api: PlanningApi;
  let httpTesting: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [PlanningApi, provideHttpClient(), provideHttpClientTesting()]
    });
    api = TestBed.inject(PlanningApi);
    httpTesting = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpTesting.verify());

  it('requests the selected local date range', () => {
    api.jobs('2026-12-07', '2026-12-13').subscribe();

    const request = httpTesting.expectOne((req) => req.url.endsWith('/api/jobs'));
    expect(request.request.params.keys()).toEqual(['from', 'to']);
    expect(request.request.params.get('from')).toBe('2026-12-07');
    expect(request.request.params.get('to')).toBe('2026-12-13');
    request.flush([]);
  });
});
