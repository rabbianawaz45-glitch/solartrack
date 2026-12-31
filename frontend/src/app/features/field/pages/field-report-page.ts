import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { AutoSync } from '../../../core/offline/auto-sync';
import { AuthService } from '../../../core/auth/auth.service';
import { FieldCache } from '../../../core/offline/field-cache';
import { ChecklistItemDto, JobDto } from '../../jobs/models/job.models';
import { JobsApi } from '../../jobs/services/jobs.api';
import { PhotoPicker } from '../components/photo-picker';
import { SignatureBox } from '../components/signature-box';
import { FieldLocationService } from '../services/field-location.service';
import { cacheJobStatus } from '../services/field-job-cache';
import { pakistanToday } from '../../../shared/utils/pakistan-date';

@Component({
  selector: 'app-field-report-page',
  standalone: true,
  imports: [
    RouterLink,
    ReactiveFormsModule,
    MatButtonModule,
    MatCardModule,
    MatCheckboxModule,
    MatFormFieldModule,
    MatInputModule,
    MatProgressSpinnerModule,
    PhotoPicker,
    SignatureBox
  ],
  template: `
    <main class="page">
      <a mat-button routerLink="/field/jobs">← Today's jobs</a>
      @if (loading()) {
        <div class="state"><mat-spinner diameter="36"></mat-spinner><span>Loading report…</span></div>
      } @else if (error()) {
        <mat-card class="state"><p role="alert">{{ error() }}</p><button mat-stroked-button (click)="load()">Retry</button></mat-card>
      } @else if (job(); as current) {
        <header><h1>{{ outcome() === 'failed' ? 'Failure report' : 'Job report' }}</h1><p>{{ current.title }} · {{ current.siteAddress }}</p></header>
        <form [formGroup]="form" (ngSubmit)="submit()">
          @if (outcome() !== 'failed') {
            <section class="section">
              <h2>Checklist</h2>
              @if (checklist().length === 0) { <p>This job type has no checklist items.</p> }
              @for (item of checklist(); track item.id) {
                <mat-checkbox [checked]="checked().has(item.id)" (change)="toggle(item.id, $event.checked)">
                  {{ item.label }} @if (item.isRequired) { <span>(required)</span> }
                </mat-checkbox>
              }
            </section>
          }
          <section class="section">
            <h2>Notes</h2>
            <mat-form-field appearance="outline">
              <mat-label>{{ outcome() === 'failed' ? 'What happened? (required)' : 'Work completed and handover notes' }}</mat-label>
              <textarea matInput rows="5" formControlName="notes"></textarea>
              @if (form.controls.notes.touched && form.controls.notes.invalid) {
                <mat-error>Enter notes (maximum 5,000 characters).</mat-error>
              }
            </mat-form-field>
          </section>
          <section class="section">
            <h2>Photos @if (outcome() !== 'failed') { <span>(at least one required)</span> }</h2>
            <app-photo-picker (photosChange)="photos.set($event)" />
          </section>
          @if (outcome() !== 'failed') {
            <section class="section">
              <app-signature-box (signatureChange)="signature.set($event)" />
            </section>
          } @else {
            <p class="hint">Photos and signature are optional for a failure report. This report is saved before the job is failed.</p>
          }
          @if (error()) { <p role="alert" class="error">{{ error() }}</p> }
          <button mat-flat-button color="primary" type="submit" [disabled]="saving() || queued()">
            {{ saving() ? 'Saving…' : queued() ? 'Report queued' : outcome() === 'failed' ? 'Save failure report & fail job' : 'Submit report & complete' }}
          </button>
        </form>
      }
    </main>
  `,
  styles: [`
    .page { max-width: 760px; margin: auto; padding: 16px 14px 32px; }
    header { margin: 12px 0 20px; } h1 { margin-bottom: 4px; } p { font-size: 16px; }
    .section { display: grid; gap: 12px; padding: 18px; margin-bottom: 14px; border-radius: 12px; background: #fff; }
    h2 { font-size: 18px; margin: 0; } h2 span, .hint { color: #475467; font-weight: 400; }
    mat-form-field { width: 100%; } mat-checkbox { min-height: 48px; }
    button[mat-flat-button] { width: 100%; min-height: 52px; font-size: 16px; }
    .error { color: #b42318; } .state { padding: 20px; display: flex; align-items: center; gap: 12px; }
  `]
})
export class FieldReportPage implements OnInit {
  private readonly api = inject(JobsApi);
  private readonly autoSync = inject(AutoSync);
  private readonly cache = inject(FieldCache);
  private readonly auth = inject(AuthService);
  private readonly location = inject(FieldLocationService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly fb = inject(FormBuilder);
  private readonly failedOutcome = this.route.snapshot.queryParamMap.get('outcome') === 'failed';

  readonly job = signal<JobDto | null>(null);
  readonly checklist = signal<ChecklistItemDto[]>([]);
  readonly checked = signal<Set<number>>(new Set());
  readonly photos = signal<File[]>([]);
  readonly signature = signal<Blob | null>(null);
  readonly loading = signal(true);
  readonly saving = signal(false);
  readonly queued = signal(false);
  readonly error = signal('');
  readonly outcome = signal<'completed' | 'failed'>(this.failedOutcome ? 'failed' : 'completed');
  private jobId = 0;
  readonly form = this.fb.nonNullable.group({
    notes: ['', [Validators.maxLength(5000), ...(this.failedOutcome ? [Validators.required] : [])]]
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
      next: (job) => {
        if (job.status !== 'started') {
          this.error.set('A report can only be submitted for a started job.');
          this.loading.set(false);
          return;
        }
        this.job.set(job);
        if (this.outcome() === 'failed') {
          this.loading.set(false);
          return;
        }
        this.loadChecklist(job.jobTypeId);
      },
      error: (error: HttpErrorResponse) => {
        void this.loadCachedJob(error);
      }
    });
  }

  toggle(itemId: number, value: boolean): void {
    this.checked.update((current) => {
      const next = new Set(current);
      if (value) next.add(itemId);
      else next.delete(itemId);
      return next;
    });
  }

  async submit(): Promise<void> {
    this.error.set('');
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    if (this.outcome() === 'completed') {
      const required = this.checklist().filter((item) => item.isRequired);
      if (required.some((item) => !this.checked().has(item.id))) {
        this.error.set('Complete every required checklist item before submitting.');
        return;
      }
      if (this.photos().length === 0) {
        this.error.set('Add at least one photo before submitting a completion report.');
        return;
      }
      if (!this.signature()) {
        this.error.set('A customer signature is required for a completion report.');
        return;
      }
    }

    this.saving.set(true);
    const submittedAt = new Date().toISOString();
    const position = await this.location.capture();
    const body = {
      notes: this.form.controls.notes.value,
      outcome: this.outcome(),
      SubmittedAt: submittedAt,
      checklist: JSON.stringify(this.checklist().map((item) => ({
        checklistItemId: item.id,
        isChecked: this.checked().has(item.id)
      }))),
      ...(position ? { latitude: position.latitude, longitude: position.longitude } : {})
    };
    const signature = this.signature();
    const files = [
      ...this.photos().map((file) => ({ field: 'Photos', blob: file, name: file.name })),
      ...(signature ? [{ field: 'Signature', blob: signature, name: 'signature.png' }] : [])
    ];
    const reportRequest = {
      jobId: this.jobId,
      path: `jobs/${this.jobId}/report`,
      body,
      files,
      multipart: true
    };
    try {
      if (this.outcome() === 'completed') {
        await this.autoSync.submitSequence([
          reportRequest,
          { jobId: this.jobId, path: `jobs/${this.jobId}/complete`, body: {} }
        ]);
      } else {
        await this.autoSync.submitSequence([
          reportRequest,
          {
            jobId: this.jobId,
            path: `jobs/${this.jobId}/fail`,
            body: { reason: this.form.controls.notes.value }
          }
        ]);
      }
      this.saving.set(false);
      this.queued.set(true);
      const current = this.job();
      const user = this.auth.user();
      if (current && user && this.outcome() === 'completed') {
        try {
          this.job.set(await cacheJobStatus(this.cache, user.id, current, 'completed'));
        } catch {
          this.error.set('The report was queued, but the offline job status could not be updated. Do not submit it again.');
          return;
        }
      }
      await this.router.navigate(['/field/jobs', this.jobId]);
    } catch (error) {
      this.saving.set(false);
      this.error.set(error instanceof Error ? error.message : 'Could not save this report on the device.');
    }
  }

  private message(error: HttpErrorResponse, fallback: string): string {
    return (error.error as { message?: string } | null)?.message ?? fallback;
  }

  private loadChecklist(jobTypeId: number): void {
    this.api.checklist(jobTypeId).subscribe({
      next: (items) => {
        this.checklist.set(items);
        this.loading.set(false);
      },
      error: (error: HttpErrorResponse) => {
        void this.loadCachedChecklist(jobTypeId, error);
      }
    });
  }

  private async loadCachedJob(error: HttpErrorResponse): Promise<void> {
    const user = this.auth.user();
    if (user && !navigator.onLine) {
      try {
        const todayJobs = await this.cache.get<JobDto[]>(`field:${user.id}:jobs:${this.jobDate()}`);
        const job = todayJobs?.find((item) => item.id === this.jobId);
        if (job?.status === 'started') {
          this.job.set(job);
          if (this.outcome() === 'failed') {
            this.loading.set(false);
          } else {
            await this.loadCachedChecklist(job.jobTypeId);
          }
          return;
        }
      } catch {
        this.error.set('Offline report data could not be read from this device.');
        this.loading.set(false);
        return;
      }
    }
    this.error.set(this.message(error, 'Could not load this job.'));
    this.loading.set(false);
  }

  private async loadCachedChecklist(jobTypeId: number, error?: HttpErrorResponse): Promise<void> {
    const user = this.auth.user();
    if (user) {
      try {
        const items = await this.cache.get<ChecklistItemDto[]>(`field:${user.id}:checklist:${jobTypeId}`);
        if (items) {
          this.checklist.set(items);
          this.loading.set(false);
          return;
        }
      } catch {
        this.error.set('Offline checklist data could not be read from this device.');
        this.loading.set(false);
        return;
      }
    }
    this.error.set(error ? this.message(error, 'Could not load the job checklist.') : 'The job checklist is not available offline.');
    this.loading.set(false);
  }

  private jobDate(): string {
    return this.job()?.jobDate ?? pakistanToday();
  }
}
