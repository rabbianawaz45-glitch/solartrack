import { HttpErrorResponse } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSnackBar, MatSnackBarModule } from '@angular/material/snack-bar';
import { AuthService } from '../../../core/auth/auth.service';
import { AutoSync } from '../../../core/offline/auto-sync';
import { FieldCache } from '../../../core/offline/field-cache';
import { OfflineQueue } from '../../../core/offline/offline-queue';
import { pakistanToday } from '../../../shared/utils/pakistan-date';
import { JobDto } from '../../jobs/models/job.models';
import { JobsApi } from '../../jobs/services/jobs.api';
import { DutyApi, DutyState } from '../services/duty.api';
import { FieldLocationService } from '../services/field-location.service';
import { SyncStatus } from '../components/sync-status';

@Component({
  selector: 'app-today-jobs-page',
  standalone: true,
  imports: [DatePipe, RouterLink, MatButtonModule, MatCardModule, MatProgressSpinnerModule, MatSnackBarModule, SyncStatus],
  template: `
    <main class="page">
      <header class="heading">
        <div><h1>Today's jobs</h1><p>{{ jobs().length }} assigned job(s) for {{ today }}</p></div>
        <app-sync-status />
      </header>

      @if (duty(); as state) {
        <section class="duty" aria-label="Duty status">
          <strong [class.on-duty]="state.isOnDuty">{{ state.isOnDuty ? 'ON DUTY' : 'OFF DUTY' }}</strong>
          @if (state.isOnDuty) {
            <span>Since {{ state.startedAt | date:'shortTime':'+0500' }}</span>
            <button mat-stroked-button type="button" (click)="endDuty()">End duty</button>
          } @else {
            <button mat-flat-button color="primary" type="button" [disabled]="dutyBusy()" (click)="startDuty()">
              Go on duty
            </button>
          }
        </section>
      }

      @if (location.error()) { <p class="error" role="status">{{ location.error() }}</p> }
      @if (error()) { <section class="error" role="alert">{{ error() }} <button mat-button (click)="load()">Retry</button></section> }
      @if (loading()) {
        <div class="state"><mat-spinner diameter="36"></mat-spinner><span>Loading today's jobs…</span></div>
      } @else if (jobs().length === 0) {
        <mat-card class="empty"><h2>No jobs assigned today</h2><p>Ask your planner if you expected to see a job.</p></mat-card>
      } @else {
        <section class="job-list" aria-label="Today's jobs">
          @for (job of jobs(); track job.id) {
            <mat-card class="job-card">
              <a class="job-title" [routerLink]="['/field/jobs', job.id]">{{ job.title }}</a>
              <span class="status" [class]="job.status">{{ job.status }}</span>
              <p class="window">{{ time(job.windowStart) }}–{{ time(job.windowEnd) }} · {{ job.priority }} priority</p>
              <p>{{ job.siteAddress }}</p>
              <a mat-flat-button color="primary" [routerLink]="['/field/jobs', job.id]">
                {{ job.status === 'assigned' ? 'Start job' : job.status === 'started' ? 'Add report & complete' : 'View job' }}
              </a>
            </mat-card>
          }
        </section>
      }
    </main>
  `,
  styles: [`
    .page { max-width: 760px; margin: auto; padding: 20px 14px; }
    .heading, .duty { display: flex; align-items: center; justify-content: space-between; gap: 12px; }
    h1 { margin-bottom: 4px; } p { font-size: 16px; }
    .duty { background: #eef4ff; border-radius: 12px; padding: 12px; margin: 18px 0; min-height: 52px; }
    .duty strong { border-radius: 99px; padding: 8px 12px; background: #eaecf0; }
    .duty strong.on-duty { background: #d1fadf; color: #05603a; }
    button, a[mat-flat-button] { min-height: 48px; }
    .job-list { display: grid; gap: 12px; }
    .job-card { padding: 18px; display: grid; gap: 8px; }
    .job-title { font-size: 20px; font-weight: 650; color: #1849a9; }
    .status { justify-self: start; border-radius: 99px; padding: 4px 10px; text-transform: capitalize; }
    .created { background: #eaecf0; } .assigned { background: #d1e9ff; color: #1849a9; }
    .started { background: #fef0c7; color: #93370d; } .completed { background: #d1fadf; color: #05603a; }
    .failed { background: #fee4e2; color: #912018; }
    .window { margin: 0; font-weight: 600; }
    .state { min-height: 180px; display: flex; gap: 12px; align-items: center; justify-content: center; }
    .empty { padding: 20px; } .error { color: #b42318; margin: 12px 0; }
    @media (max-width: 560px) { .heading { align-items: flex-start; flex-direction: column; } .duty { flex-wrap: wrap; } }
  `]
})
export class TodayJobsPage implements OnInit, OnDestroy {
  private readonly api = inject(JobsApi);
  private readonly dutyApi = inject(DutyApi);
  readonly location = inject(FieldLocationService);
  private readonly autoSync = inject(AutoSync);
  private readonly cache = inject(FieldCache);
  private readonly queue = inject(OfflineQueue);
  private readonly auth = inject(AuthService);
  private readonly snackBar = inject(MatSnackBar);

  readonly today = pakistanToday();
  readonly jobs = signal<JobDto[]>([]);
  readonly duty = signal<DutyState | null>(null);
  readonly loading = signal(true);
  readonly dutyBusy = signal(false);
  readonly error = signal('');
  private refreshHandle?: number;

  ngOnInit(): void {
    this.load();
    this.refreshHandle = window.setInterval(() => {
      void this.refreshQueue();
      if (navigator.onLine) this.load(false);
    }, 30_000);
    void this.refreshQueue();
  }

  ngOnDestroy(): void {
    if (this.refreshHandle !== undefined) window.clearInterval(this.refreshHandle);
  }

  load(showSpinner = true): void {
    if (showSpinner) this.loading.set(true);
    this.error.set('');
    this.api.mine(this.today).subscribe({
      next: (jobs) => {
        this.jobs.set(jobs);
        this.loading.set(false);
        void this.cacheJobs(jobs);
      },
      error: (error: HttpErrorResponse) => {
        void this.loadCachedJobs(error);
      }
    });
    this.dutyApi.current().subscribe({
      next: (duty) => {
        this.applyDuty(duty);
        this.saveDuty(duty);
      },
      error: (error: HttpErrorResponse) => void this.loadSavedDuty(error)
    });
  }

  private applyDuty(duty: DutyState): void {
    this.duty.set(duty);
    if (duty.isOnDuty) this.location.start();
    else this.location.stop();
  }

  private saveDuty(duty: DutyState): void {
    const user = this.auth.user();
    // Saving only helps offline reopening, so a storage failure is ignored.
    if (user) void this.cache.put(`field:${user.id}:duty`, duty).catch(() => {});
  }

  /** Offline, the app must remember that the technician had already gone on duty. */
  private async loadSavedDuty(error: HttpErrorResponse): Promise<void> {
    const user = this.auth.user();
    const saved = user ? await this.cache.get<DutyState>(`field:${user.id}:duty`).catch(() => null) : null;
    const expired = saved?.expiresAt ? Date.parse(saved.expiresAt) <= Date.now() : false;
    if (saved && !expired) this.applyDuty(saved);
    else this.error.set(this.message(error, 'Could not load duty status.'));
  }

  startDuty(): void {
    this.dutyBusy.set(true);
    this.dutyApi.start().subscribe({
      next: (state) => {
        this.duty.set(state);
        this.saveDuty(state);
        this.location.start();
        this.dutyBusy.set(false);
        this.snackBar.open('You are on duty. Location sharing is active.', 'Close', { duration: 4000 });
      },
      error: (error: HttpErrorResponse) => {
        this.error.set(this.message(error, 'Could not start duty. You need a job assigned today and a network connection.'));
        this.dutyBusy.set(false);
      }
    });
  }

  endDuty(): void {
    if (!window.confirm('End duty? Location sharing will stop immediately.')) return;
    this.location.stop();
    const offDuty = { isOnDuty: false, sessionId: null, startedAt: null, expiresAt: null, openJobsToday: 0 };
    this.duty.set(offDuty);
    this.saveDuty(offDuty);
    void this.autoSync.submit({
      jobId: null,
      path: 'duty/end',
      body: { clientActionAt: new Date().toISOString() }
    }).catch(() => {
      this.error.set('Could not save the end-duty request on this device.');
    });
    void this.refreshQueue();
  }

  time(value: string): string { return value.slice(0, 5); }

  private async refreshQueue(): Promise<void> {
    const user = this.auth.user();
    if (!user) return;
    await this.queue.refresh(user.id);
  }

  private async loadCachedJobs(error: HttpErrorResponse): Promise<void> {
    const user = this.auth.user();
    if (user && !navigator.onLine) {
      try {
        const jobs = await this.cache.get<JobDto[]>(`field:${user.id}:jobs:${this.today}`);
        if (jobs) {
          this.jobs.set(jobs);
          this.loading.set(false);
          return;
        }
      } catch {
        this.error.set('Offline job data could not be read from this device.');
        this.loading.set(false);
        return;
      }
    }
    this.error.set(this.message(error, "Could not load today's jobs."));
    this.loading.set(false);
  }

  private async cacheJobs(jobs: JobDto[]): Promise<void> {
    const user = this.auth.user();
    if (!user) return;
    try {
      await this.cache.put(`field:${user.id}:jobs:${this.today}`, jobs);
      const jobTypeIds = [...new Set(jobs.map((job) => job.jobTypeId))];
      await Promise.all(jobTypeIds.map(async (jobTypeId) => {
        const checklist = await firstValueFrom(this.api.checklist(jobTypeId));
        await this.cache.put(`field:${user.id}:checklist:${jobTypeId}`, checklist);
      }));
    } catch {
      this.error.set('Offline job data could not be saved on this device.');
    }
  }

  private message(error: HttpErrorResponse, fallback: string): string {
    return (error.error as { message?: string } | null)?.message ?? fallback;
  }
}
