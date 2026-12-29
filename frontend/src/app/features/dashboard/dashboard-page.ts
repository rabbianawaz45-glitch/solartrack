import { DatePipe } from '@angular/common';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { RouterLink } from '@angular/router';
import { environment } from '../../../environments/environment';

export interface Dashboard {
  generatedAt: string;
  completedToday: number;
  inProgress: number;
  overdue: number;
  unassigned: number;
  atRiskCount: number;
  atRisk: {
    jobId: number; title: string; siteName: string; technicianName: string;
    windowStart: string; windowEnd: string; lateByMinutes: number;
  }[];
}

@Component({
  selector: 'app-dashboard-page',
  imports: [DatePipe, RouterLink, MatButtonModule, MatProgressSpinnerModule],
  template: `
    <main>
      <header>
        <h1>Dashboard</h1>
        <button mat-stroked-button type="button" [disabled]="loading()" (click)="load()">Refresh</button>
      </header>
      @if (loading()) {
        <mat-spinner diameter="40" aria-label="Loading dashboard" />
      } @else if (error()) {
        <p class="late" role="alert">{{ error() }}</p>
        <button mat-flat-button type="button" (click)="load()">Retry</button>
      } @else if (data(); as d) {
        <p>Updated {{ d.generatedAt | date: 'EEEE d MMMM y, HH:mm' : '+0500' }}</p>
        <section class="cards">
          @for (card of cards; track card.filter) {
            <a class="card" [class]="'card ' + card.filter" routerLink="/office/jobs" [queryParams]="{ filter: card.filter }">
              <span>{{ card.label }}</span>
              <strong>{{ d[card.key] }}</strong>
              <span>View these jobs ›</span>
            </a>
          }
        </section>
        <h2>
          <a routerLink="/office/jobs" [queryParams]="{ filter: 'atrisk' }">At risk ({{ d.atRiskCount }})</a>
        </h2>
        <p>Assigned, window began more than 15 minutes ago, not started.</p>
        @if (d.atRisk.length) {
          <div class="scroll">
            <table>
              <thead><tr><th>Time window</th><th>Site</th><th>Technician</th><th>Status</th><th>Late by</th></tr></thead>
              <tbody>
                @for (job of d.atRisk; track job.jobId) {
                  <tr>
                    <td>{{ job.windowStart.slice(0, 5) }} – {{ job.windowEnd.slice(0, 5) }}</td>
                    <td><a [routerLink]="['/office/jobs', job.jobId]">{{ job.siteName }}</a></td>
                    <td>{{ job.technicianName }}</td>
                    <td><span class="badge">Assigned</span></td>
                    <td class="late">{{ lateBy(job.lateByMinutes) }}</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        } @else {
          <p>No jobs are at risk.</p>
          <a mat-stroked-button routerLink="/office/day">Open day view</a>
        }
      }
    </main>`,
  styles: `
    main { max-width: 1100px; margin: 0 auto; padding: 24px 16px; }
    header { display: flex; justify-content: space-between; align-items: center; gap: 12px; }
    .cards { display: grid; grid-template-columns: repeat(auto-fit, minmax(200px, 1fr)); gap: 16px; }
    .card { display: grid; gap: 8px; padding: 16px; border: 1px solid #ddd; border-left: 6px solid #6b7280;
      border-radius: 8px; color: inherit; text-decoration: none; }
    .card strong { font-size: 40px; }
    .completedtoday { border-left-color: #15803d; }
    .inprogress { border-left-color: #d97706; }
    .overdue { border-left-color: #b3261e; }
    .scroll { overflow-x: auto; }
    table { width: 100%; border-collapse: collapse; }
    th, td { text-align: left; padding: 12px 8px; border-bottom: 1px solid #ddd; white-space: nowrap; }
    .badge { padding: 4px 12px; border-radius: 16px; background: #dbeafe; color: #1e40af; }
    .late { color: #b3261e; }`
})
export class DashboardPage implements OnInit {
  private readonly http = inject(HttpClient);
  readonly data = signal<Dashboard | null>(null);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly cards = [
    { label: 'Completed today', key: 'completedToday', filter: 'completedtoday' },
    { label: 'In progress', key: 'inProgress', filter: 'inprogress' },
    { label: 'Overdue', key: 'overdue', filter: 'overdue' },
    { label: 'Unassigned', key: 'unassigned', filter: 'unassigned' }
  ] as const;

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.error.set('');
    this.http.get<Dashboard>(`${environment.apiBaseUrl}/api/dashboard`).subscribe({
      next: (data) => {
        this.data.set(data);
        this.loading.set(false);
      },
      error: (error: HttpErrorResponse) => {
        this.error.set(error.error?.message ?? 'Could not load the dashboard.');
        this.loading.set(false);
      }
    });
  }

  lateBy(minutes: number): string {
    const hours = Math.floor(minutes / 60);
    return hours ? `${hours} h ${minutes % 60} min` : `${minutes} min`;
  }
}
