import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { DashboardPage } from './dashboard-page';

describe('DashboardPage', () => {
  function open(response: unknown) {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: HttpClient, useValue: { get: () => response } }]
    });
    const fixture = TestBed.createComponent(DashboardPage);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('shows the four figures, each linking to its filtered job list', () => {
    const page = open(of({ generatedAt: '2026-12-29T05:00:00Z', completedToday: 1, inProgress: 2,
      overdue: 3, unassigned: 4, atRiskCount: 0, atRisk: [] }));

    const cards = Array.from(page.querySelectorAll<HTMLAnchorElement>('.card'));
    expect(cards.map((card) => card.querySelector('strong')!.textContent)).toEqual(['1', '2', '3', '4']);
    expect(cards[2].getAttribute('href')).toBe('/office/jobs?filter=overdue');
    expect(page.textContent).toContain('No jobs are at risk.');
  });

  it('offers Retry when loading fails', () => {
    const page = open(throwError(() => new HttpErrorResponse({ status: 500 })));
    expect(page.textContent).toContain('Could not load the dashboard.');
    expect(page.textContent).toContain('Retry');
  });
});
