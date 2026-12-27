import { HttpErrorResponse } from '@angular/common/http';
import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { forkJoin, of } from 'rxjs';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSnackBar, MatSnackBarModule } from '@angular/material/snack-bar';
import {
  ApiErrorResponse,
  HistoryEntryDto,
  JobDto,
  ReportDto,
  ReportVerificationDto
} from '../models/job.models';
import { JobsApi } from '../services/jobs.api';

@Component({
  selector: 'app-job-detail-page',
  standalone: true,
  imports: [
    DatePipe,
    DecimalPipe,
    ReactiveFormsModule,
    RouterLink,
    MatButtonModule,
    MatCardModule,
    MatFormFieldModule,
    MatInputModule,
    MatProgressSpinnerModule,
    MatSnackBarModule
  ],
  templateUrl: './job-detail-page.html',
  styleUrl: './job-detail-page.scss'
})
export class JobDetailPage implements OnInit, OnDestroy {
  private readonly fb = inject(FormBuilder);
  private readonly api = inject(JobsApi);
  private readonly route = inject(ActivatedRoute);
  private readonly snackBar = inject(MatSnackBar);

  readonly job = signal<JobDto | null>(null);
  readonly history = signal<HistoryEntryDto[]>([]);
  readonly report = signal<ReportDto | null>(null);
  readonly loading = signal(true);
  readonly loadError = signal<string | null>(null);
  readonly actionError = signal<string | null>(null);
  readonly mediaErrors = signal<string[]>([]);
  readonly photoUrls = signal<Record<number, string>>({});
  readonly signatureUrl = signal<string | null>(null);
  readonly savingFailure = signal(false);
  readonly failureEditorOpen = signal(false);

  readonly failureForm = this.fb.nonNullable.group({
    reason: ['', [Validators.required, Validators.maxLength(1000)]]
  });

  private readonly mediaObjectUrls = new Set<string>();
  private readonly router = inject(Router);
  readonly verification = signal<ReportVerificationDto | null>(null);
  readonly verifying = signal(false);
  readonly verifyError = signal<string | null>(null);
  readonly creatingFollowUp = signal(false);
  private jobId = 0;

  ngOnInit(): void {
    const id = Number(this.route.snapshot.paramMap.get('id'));
    if (!Number.isInteger(id) || id < 1) {
      this.loading.set(false);
      this.loadError.set('The job id is invalid.');
      return;
    }
    this.jobId = id;
    this.load();
  }

  ngOnDestroy(): void {
    this.releaseMedia();
  }

  load(): void {
    this.releaseMedia();
    this.verification.set(null);
    this.verifyError.set(null);
    this.loading.set(true);
    this.loadError.set(null);
    this.actionError.set(null);
    this.mediaErrors.set([]);
    this.api.get(this.jobId).subscribe({
      next: (job) => {
        this.job.set(job);
        forkJoin({
          history: this.api.history(job.id),
          report: job.reportOutcome ? this.api.report(job.id) : of(null)
        }).subscribe({
          next: (result) => {
            this.history.set(result.history);
            this.report.set(result.report);
            this.loading.set(false);
            if (result.report) this.loadMedia(result.report);
          },
          error: (error: HttpErrorResponse) => {
            this.loading.set(false);
            this.loadError.set(this.errorBody(error)?.message ?? 'Could not load the job history or report.');
          }
        });
      },
      error: (error: HttpErrorResponse) => {
        this.loading.set(false);
        this.loadError.set(this.errorBody(error)?.message ?? 'Could not load this job.');
      }
    });
  }

  failJob(): void {
    if (this.failureForm.invalid) {
      this.failureForm.markAllAsTouched();
      return;
    }
    this.savingFailure.set(true);
    this.api.fail(this.jobId, this.failureForm.getRawValue()).subscribe({
      next: () => {
        this.savingFailure.set(false);
        this.failureEditorOpen.set(false);
        this.snackBar.open('Job failed and the status trail was updated.', 'Close', { duration: 4000 });
        this.load();
      },
      error: (error: HttpErrorResponse) => {
        this.savingFailure.set(false);
        const body = this.errorBody(error);
        this.actionError.set(body?.message ?? 'Could not fail this job.');
        const reasonError = body?.fieldErrors.find((field) => field.field === 'reason');
        if (reasonError) this.failureForm.controls.reason.setErrors({ server: reasonError.message });
      }
    });
  }

  verifyReport(): void {
    this.verifying.set(true);
    this.verification.set(null);
    this.verifyError.set(null);
    this.api.verifyReport(this.jobId).subscribe({
      next: (result) => {
        this.verification.set(result);
        this.verifying.set(false);
      },
      error: (error: HttpErrorResponse) => {
        this.verifyError.set(this.errorBody(error)?.message ?? 'Could not verify the report. Try again.');
        this.verifying.set(false);
      }
    });
  }

  createFollowUp(): void {
    this.creatingFollowUp.set(true);
    this.actionError.set(null);
    this.api.followUp(this.jobId).subscribe({
      next: ({ job }) => {
        this.snackBar.open('Follow-up job created. Set its date and technician.', 'Close', { duration: 4000 });
        void this.router.navigate(['/office/jobs', job.id, 'edit']);
      },
      error: (error: HttpErrorResponse) => {
        this.actionError.set(this.errorBody(error)?.message ?? 'Could not create the follow-up job.');
        this.creatingFollowUp.set(false);
      }
    });
  }

  time(value: string): string {
    return value.slice(0, 5);
  }

  private loadMedia(report: ReportDto): void {
    for (const photo of report.photos) {
      this.api.photo(report.jobId, photo.id).subscribe({
        next: (blob) => {
          const url = URL.createObjectURL(blob);
          this.mediaObjectUrls.add(url);
          this.photoUrls.update((urls) => ({ ...urls, [photo.id]: url }));
        },
        error: () => this.mediaErrors.update((errors) => [...errors, `Photo ${photo.id} could not be loaded.`])
      });
    }

    if (report.hasSignature) {
      this.api.signature(report.jobId).subscribe({
        next: (blob) => {
          const url = URL.createObjectURL(blob);
          this.mediaObjectUrls.add(url);
          this.signatureUrl.set(url);
        },
        error: () => this.mediaErrors.update((errors) => [...errors, 'The signature could not be loaded.'])
      });
    }
  }

  private releaseMedia(): void {
    for (const url of this.mediaObjectUrls) URL.revokeObjectURL(url);
    this.mediaObjectUrls.clear();
    this.photoUrls.set({});
    this.signatureUrl.set(null);
  }

  private errorBody(error: HttpErrorResponse): ApiErrorResponse | undefined {
    return error.error as ApiErrorResponse | undefined;
  }
}
