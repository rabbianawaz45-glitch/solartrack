import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar, MatSnackBarModule } from '@angular/material/snack-bar';
import { CustomersSitesApi } from '../../customers-sites/services/customers-sites.api';
import { CustomerDto, SiteDto } from '../../customers-sites/models/catalog.models';
import { pakistanToday } from '../../../shared/utils/pakistan-date';
import {
  ApiErrorResponse,
  AssignJobRequest,
  JobDto,
  JobPriority,
  JobTypeDto,
  JobSaveResponse,
  TechnicianDto
} from '../models/job.models';
import { JobsApi } from '../services/jobs.api';

@Component({
  selector: 'app-job-editor-page',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatButtonModule,
    MatCardModule,
    MatFormFieldModule,
    MatInputModule,
    MatProgressSpinnerModule,
    MatSelectModule,
    MatSnackBarModule
  ],
  templateUrl: './job-editor-page.html',
  styleUrl: './job-editor-page.scss'
})
export class JobEditorPage implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly api = inject(JobsApi);
  private readonly catalog = inject(CustomersSitesApi);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly snackBar = inject(MatSnackBar);

  readonly loading = signal(true);
  readonly saving = signal(false);
  readonly error = signal<string | null>(null);
  readonly loadError = signal<string | null>(null);
  readonly dateError = signal<string | null>(null);
  readonly currentJob = signal<JobDto | null>(null);
  readonly latestConflict = signal<JobDto | null>(null);
  readonly customers = signal<CustomerDto[]>([]);
  readonly sites = signal<SiteDto[]>([]);
  readonly selectedCustomerId = signal<number | null>(null);
  readonly jobTypes = signal<JobTypeDto[]>([]);
  readonly technicians = signal<TechnicianDto[]>([]);
  readonly isEdit = signal(false);
  readonly originalDate = signal<string | null>(null);
  private editId: number | null = null;
  readonly today = pakistanToday();
  readonly priorities: JobPriority[] = ['low', 'normal', 'high'];

  readonly form = this.fb.nonNullable.group({
    title: ['', [Validators.required, Validators.maxLength(150)]],
    description: ['', [Validators.maxLength(5000)]],
    siteId: [0, [Validators.required, Validators.min(1)]],
    jobTypeId: [0, [Validators.required, Validators.min(1)]],
    jobDate: [this.today, [Validators.required]],
    windowStart: ['09:00', [Validators.required]],
    windowEnd: ['10:00', [Validators.required]],
    priority: ['normal' as JobPriority, [Validators.required]],
    assignedTo: [0]
  });

  readonly assignmentForm = this.fb.nonNullable.group({
    technicianId: [0, [Validators.required, Validators.min(1)]],
    jobDate: ['', [Validators.required]]
  });

  ngOnInit(): void {
    const idText = this.route.snapshot.paramMap.get('id');
    const id = idText === null ? null : Number(idText);
    if (idText !== null && (!Number.isInteger(id) || id === null || id < 1)) {
      void this.router.navigate(['/office/jobs']);
      return;
    }

    this.isEdit.set(id !== null);
    this.editId = id;
    this.loadOptions(id);
  }

  reload(): void {
    if (this.latestConflict() && this.editId !== null) {
      this.latestConflict.set(null);
      this.loadJob(this.editId);
      return;
    }
    this.loadOptions(this.editId);
  }

  private loadOptions(id: number | null): void {
    this.loading.set(true);
    this.loadError.set(null);
    this.error.set(null);
    forkJoin({
      customers: this.catalog.getCustomers(),
      sites: this.catalog.getSites(),
      jobTypes: this.api.jobTypes(),
      technicians: this.api.technicians()
    }).subscribe({
      next: (options) => {
        this.customers.set(options.customers);
        this.sites.set(options.sites);
        const firstCustomerWithSite = options.customers.find((customer) =>
          options.sites.some((site) => site.customerId === customer.id)
        );
        this.selectedCustomerId.set(firstCustomerWithSite?.id ?? null);
        this.jobTypes.set(options.jobTypes);
        this.technicians.set(options.technicians.filter((technician) => technician.isActive));
        if (id === null) {
          this.form.controls.siteId.setValue(
            options.sites.find((site) => site.customerId === firstCustomerWithSite?.id)?.id ?? 0
          );
          this.form.controls.jobTypeId.setValue(options.jobTypes[0]?.id ?? 0);
          this.loading.set(false);
          return;
        }
        this.loadJob(id);
      },
      error: (error: HttpErrorResponse) => this.failLoad(error)
    });
  }

  save(): void {
    this.error.set(null);
    this.dateError.set(null);
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const values = this.form.getRawValue();
    if (values.windowEnd <= values.windowStart) {
      this.error.set('The time window must end after it starts.');
      return;
    }
    const originalDate = this.originalDate();
    if (values.jobDate < this.today && (originalDate === null || values.jobDate !== originalDate)) {
      this.dateError.set('A job date cannot be in the past. Reschedule it to today or a future date.');
      return;
    }

    this.saving.set(true);
    const job = this.currentJob();
    const request = job
      ? this.api.update(job.id, {
          version: job.version,
          title: values.title,
          description: values.description,
          jobTypeId: values.jobTypeId,
          jobDate: values.jobDate,
          windowStart: values.windowStart,
          windowEnd: values.windowEnd,
          priority: values.priority
        })
      : this.api.create({
          title: values.title,
          description: values.description,
          siteId: values.siteId,
          jobTypeId: values.jobTypeId,
          jobDate: values.jobDate,
          windowStart: values.windowStart,
          windowEnd: values.windowEnd,
          priority: values.priority,
          assignedTo: values.assignedTo > 0 ? values.assignedTo : null
        });

    request.subscribe({
      next: (response) => this.saved(response, job ? 'Job updated.' : 'Job created.'),
      error: (error: HttpErrorResponse) => this.handleError(error)
    });
  }

  assign(): void {
    const job = this.currentJob();
    if (!job) return;
    this.error.set(null);
    this.dateError.set(null);
    if (this.assignmentForm.invalid) {
      this.assignmentForm.markAllAsTouched();
      return;
    }
    const values = this.assignmentForm.getRawValue();
    if (values.jobDate < this.today && values.jobDate !== job.jobDate) {
      this.dateError.set('An overdue job can only be rescheduled to today or a future date.');
      return;
    }
    if (values.technicianId === job.assignedTo && values.jobDate === job.jobDate) {
      this.error.set('Choose a different technician or a new date.');
      return;
    }

    const request: AssignJobRequest = {
      version: job.version,
      technicianId: values.technicianId
    };
    if (values.jobDate !== job.jobDate) request.jobDate = values.jobDate;

    this.saving.set(true);
    this.api.assign(job.id, request).subscribe({
      next: (response) => this.saved(response, 'Assignment saved.'),
      error: (error: HttpErrorResponse) => this.handleError(error)
    });
  }

  sitesForCustomer(customerId: number): SiteDto[] {
    return this.sites().filter((site) => site.customerId === customerId);
  }

  selectCustomer(customerId: number): void {
    this.selectedCustomerId.set(customerId);
    this.form.controls.siteId.setValue(this.sitesForCustomer(customerId)[0]?.id ?? 0);
  }

  customerName(customerId: number): string {
    return this.customers().find((customer) => customer.id === customerId)?.name ?? '';
  }

  private loadJob(id: number): void {
    this.loading.set(true);
    this.loadError.set(null);
    this.error.set(null);
    this.api.get(id).subscribe({
      next: (job) => {
        this.currentJob.set(job);
        this.originalDate.set(job.jobDate);
        this.form.reset({
          title: job.title,
          description: job.description,
          siteId: job.siteId,
          jobTypeId: job.jobTypeId,
          jobDate: job.jobDate,
          windowStart: job.windowStart.slice(0, 5),
          windowEnd: job.windowEnd.slice(0, 5),
          priority: job.priority,
          assignedTo: job.assignedTo ?? 0
        });
        this.assignmentForm.reset({
          technicianId: job.assignedTo ?? 0,
          jobDate: job.jobDate
        });
        this.loading.set(false);
      },
      error: (error: HttpErrorResponse) => this.failLoad(error)
    });
  }

  private saved(response: JobSaveResponse, message: string): void {
    this.saving.set(false);
    if (response.warnings.length) {
      // Stays open until closed, so the planner does not miss the overlap.
      this.snackBar.open(`${message} Warning: ${response.warnings.join(' ')}`, 'Close');
    } else {
      this.snackBar.open(message, 'Close', { duration: 3000 });
    }
    void this.router.navigate(['/office/jobs', response.job.id]);
  }

  private handleError(error: HttpErrorResponse): void {
    this.saving.set(false);
    const body = this.errorBody(error);
    this.error.set(body?.message ?? 'The job could not be saved.');
    this.latestConflict.set(error.status === 409 ? this.jobFromDetails(body?.details) : null);
    for (const field of body?.fieldErrors ?? []) {
      this.form.get(field.field)?.setErrors({ server: field.message });
      this.assignmentForm.get(field.field)?.setErrors({ server: field.message });
    }
  }

  private failLoad(error: HttpErrorResponse): void {
    this.loading.set(false);
    this.loadError.set(this.errorBody(error)?.message ?? 'Could not load job form data.');
  }

  private errorBody(error: HttpErrorResponse): ApiErrorResponse | undefined {
    return error.error as ApiErrorResponse | undefined;
  }

  private jobFromDetails(details: unknown): JobDto | null {
    if (!isJobDto(details)) return null;
    return details;
  }
}

function isJobDto(value: unknown): value is JobDto {
  return (
    typeof value === 'object' &&
    value !== null &&
    'id' in value &&
    typeof value.id === 'number' &&
    'version' in value &&
    typeof value.version === 'number' &&
    'title' in value &&
    typeof value.title === 'string' &&
    'status' in value &&
    (value.status === 'created' ||
      value.status === 'assigned' ||
      value.status === 'started' ||
      value.status === 'completed' ||
      value.status === 'failed') &&
    'jobDate' in value &&
    typeof value.jobDate === 'string'
  );
}
