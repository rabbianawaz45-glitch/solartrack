import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { ReactiveFormsModule, FormBuilder, Validators } from '@angular/forms';
import { AutoSync } from '../../../core/offline/auto-sync';
import { AuthService } from '../../../core/auth/auth.service';
import { FieldCache } from '../../../core/offline/field-cache';
import { pakistanToday } from '../../../shared/utils/pakistan-date';
import { FieldLocationService } from '../services/field-location.service';
import { JobDto } from '../../jobs/models/job.models';
import { JobsApi } from '../../jobs/services/jobs.api';
import { cacheJobStatus } from '../services/field-job-cache';

@Component({
  selector: 'app-field-job-page',
  standalone: true,
  imports: [RouterLink, ReactiveFormsModule, MatButtonModule, MatCardModule, MatFormFieldModule, MatInputModule, MatProgressSpinnerModule],
  template: `
    <main class="page">
      <a mat-button routerLink="/field/jobs">← Today's jobs</a>
      @if (loading()) {
        <div class="state"><mat-spinner diameter="36"></mat-spinner><span>Loading job…</span></div>
      } @else if (error()) {
        <mat-card class="state"><p role="alert">{{ error() }}</p><button mat-stroked-button (click)="load()">Retry</button></mat-card>
      } @else if (job(); as current) {
        <mat-card class="card">
          <span class="status" [class]="current.status">{{ current.status }}</span>
          <h1>{{ current.title }}</h1>
          <p class="window">{{ current.jobDate }} · {{ time(current.windowStart) }}–{{ time(current.windowEnd) }}</p>
          <h2>{{ current.customerName }}</h2>
          <p><a [href]="'tel:' + current.customerPhone">{{ current.customerPhone }}</a></p>
          <h2>Site</h2>
          <p>{{ current.siteAddress }}</p>
          <a mat-stroked-button target="_blank" rel="noopener noreferrer"
             [href]="'https://www.google.com/maps/search/?api=1&query=' + current.siteLatitude + ',' + current.siteLongitude">
            Open in maps
          </a>
          <h2>Job details</h2>
          <p class="description">{{ current.description }}</p>
          @if (current.status === 'assigned') {
            <button mat-flat-button color="primary" type="button" [disabled]="saving()" (click)="start()">
              {{ saving() ? 'Saving… please wait' : 'Start job' }}
            </button>
          }
          @if (current.status === 'started') {
            <a mat-flat-button color="primary" [routerLink]="['/field/jobs', current.id, 'report']">Add report & complete</a>
            <a mat-button [routerLink]="['/field/jobs', current.id, 'report']" [queryParams]="{ outcome: 'failed' }">
              Add optional failure report
            </a>
            <button mat-stroked-button color="warn" type="button" (click)="showFailure.set(!showFailure())">Fail job</button>
            @if (showFailure()) {
              <form [formGroup]="failureForm" (ngSubmit)="fail()">
                <mat-form-field appearance="outline">
                  <mat-label>Reason for failure</mat-label>
                  <textarea matInput rows="4" formControlName="reason" maxlength="1000"></textarea>
                  @if (failureForm.controls.reason.touched && failureForm.controls.reason.invalid) {
                    <mat-error>A reason is required (maximum 1,000 characters).</mat-error>
                  }
                </mat-form-field>
                <button mat-button type="button" (click)="showFailure.set(false)">Cancel</button>
                <button mat-flat-button color="warn" type="submit" [disabled]="saving()">Confirm fail</button>
              </form>
            }
          }
          @if (actionError()) { <p class="error" role="alert">{{ actionError() }}</p> }
        </mat-card>
      }
    </main>
  `,
  styles: [`
    .page { max-width: 760px; margin: auto; padding: 16px 14px; }
    .card { padding: 20px; display: grid; gap: 10px; }
    h1, h2, p { margin: 0; } h2 { margin-top: 12px; font-size: 18px; }
    .description { white-space: pre-wrap; } .window { font-weight: 600; }
    .status { justify-self: start; padding: 6px 12px; border-radius: 99px; text-transform: capitalize; }
    .created { background: #eaecf0; } .assigned { background: #d1e9ff; color: #1849a9; }
    .started { background: #fef0c7; color: #93370d; } .completed { background: #d1fadf; color: #05603a; }
    .failed { background: #fee4e2; color: #912018; }
    button, a[mat-flat-button], a[mat-stroked-button] { min-height: 48px; }
    form { display: grid; gap: 8px; margin-top: 12px; } .error { color: #b42318; }
    .state { padding: 20px; min-height: 120px; display: flex; align-items: center; gap: 12px; }
  `]
})
export class FieldJobPage implements OnInit {
  private readonly api = inject(JobsApi);
  private readonly autoSync = inject(AutoSync);
  private readonly cache = inject(FieldCache);
  private readonly auth = inject(AuthService);
  private readonly location = inject(FieldLocationService);
  private readonly route = inject(ActivatedRoute);
  private readonly fb = inject(FormBuilder);
  private jobId = 0;

  readonly job = signal<JobDto | null>(null);
  readonly loading = signal(true);
  readonly saving = signal(false);
  readonly error = signal('');
  readonly actionError = signal('');
  readonly showFailure = signal(false);
  readonly failureForm = this.fb.nonNullable.group({
    reason: ['', [Validators.required, Validators.maxLength(1000)]]
  });

  ngOnInit(): void {
    this.jobId = Number(this.route.snapshot.paramMap.get('id'));
    if (!Number.isInteger(this.jobId) || this.jobId < 1) {
      this.loading.set(false);
      this.error.set('The job id is invalid.');
      return;
    }
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.error.set('');
    this.api.get(this.jobId).subscribe({
      next: (job) => { this.job.set(job); this.loading.set(false); },
      error: (error: HttpErrorResponse) => {
        void this.loadCachedJob(error);
      }
    });
  }

  async start(): Promise<void> {
    if (this.saving()) return;
    if (!window.confirm('Start this job?')) return;
    if (!this.location.isOnDuty()) {
      this.actionError.set('Go on duty before starting a job.');
      return;
    }
    // Reading GPS can take 10 seconds, so the button locks before it, not after.
    this.saving.set(true);
    const clientActionAt = new Date().toISOString();
    const position = await this.location.capture();
    const body: Record<string, string | number> = { clientActionAt };
    if (position) {
      body['latitude'] = position.latitude;
      body['longitude'] = position.longitude;
      body['accuracyM'] = position.accuracyM;
    }
    await this.enqueue('start', body);
  }

  async fail(): Promise<void> {
    if (this.failureForm.invalid) {
      this.failureForm.markAllAsTouched();
      return;
    }
    if (!window.confirm('Fail this job with the entered reason?')) return;
    await this.enqueue('fail', this.failureForm.getRawValue());
  }

  time(value: string): string { return value.slice(0, 5); }

  private async enqueue(
    action: 'start' | 'fail',
    body: Record<string, string | number | boolean | null>
  ): Promise<void> {
    this.saving.set(true);
    this.actionError.set('');
    try {
      await this.autoSync.submit({ jobId: this.jobId, path: `jobs/${this.jobId}/${action}`, body });
      this.saving.set(false);
      const current = this.job();
      const user = this.auth.user();
      if (current && user) {
        const status = action === 'start' ? 'started' : 'failed';
        this.job.set({ ...current, status });
        try {
          this.job.set(await cacheJobStatus(
            this.cache,
            user.id,
            current,
            status
          ));
        } catch {
          this.actionError.set('The action was queued, but the offline job status could not be updated.');
        }
      }
    } catch (error) {
      this.saving.set(false);
      this.actionError.set(error instanceof Error ? error.message : 'Could not save this action on the device.');
    }
  }

  private message(error: HttpErrorResponse, fallback: string): string {
    return (error.error as { message?: string } | null)?.message ?? fallback;
  }

  private async loadCachedJob(error: HttpErrorResponse): Promise<void> {
    const user = this.auth.user();
    if (user && !navigator.onLine) {
      try {
        const jobs = await this.cache.get<JobDto[]>(`field:${user.id}:jobs:${pakistanToday()}`);
        const job = jobs?.find((item) => item.id === this.jobId);
        if (job) {
          this.job.set(job);
          this.loading.set(false);
          return;
        }
      } catch {
        this.error.set('Offline job data could not be read from this device.');
        this.loading.set(false);
        return;
      }
    }
    this.error.set(this.message(error, 'Could not load this job.'));
    this.loading.set(false);
  }
}
