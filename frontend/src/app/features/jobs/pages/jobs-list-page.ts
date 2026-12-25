import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar, MatSnackBarModule } from '@angular/material/snack-bar';
import { JobsApi } from '../services/jobs.api';
import { ApiErrorResponse, JobDto } from '../models/job.models';

const FILTERS = ['overdue', 'atrisk', 'unassigned', 'inprogress', 'completedtoday'] as const;

const FILTER_LABELS: Record<(typeof FILTERS)[number], string> = {
  overdue: 'Overdue',
  atrisk: 'At risk',
  unassigned: 'Unassigned',
  inprogress: 'In progress',
  completedtoday: 'Completed today'
};

function isFilter(value: string | null): value is (typeof FILTERS)[number] {
  return value !== null && FILTERS.some((filter) => filter === value);
}

@Component({
  selector: 'app-jobs-list-page',
  standalone: true,
  imports: [
    RouterLink,
    MatButtonModule,
    MatCardModule,
    MatProgressSpinnerModule,
    MatSelectModule,
    MatSnackBarModule
  ],
  templateUrl: './jobs-list-page.html',
  styleUrl: './jobs-list-page.scss'
})
export class JobsListPage implements OnInit {
  private readonly api = inject(JobsApi);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly snackBar = inject(MatSnackBar);

  readonly jobs = signal<JobDto[]>([]);
  readonly loading = signal(true);
  readonly loadError = signal<string | null>(null);
  readonly filter = signal<(typeof FILTERS)[number] | null>(null);
  readonly filters = FILTERS;
  readonly filterLabels = FILTER_LABELS;

  ngOnInit(): void {
    this.route.queryParamMap.subscribe((params) => {
      const requested = params.get('filter');
      const selected = isFilter(requested) ? requested : null;
      this.filter.set(selected);
      this.load(selected ?? undefined);
    });
  }

  load(filter = this.filter() ?? undefined): void {
    this.loading.set(true);
    this.loadError.set(null);
    this.api.list(filter).subscribe({
      next: (jobs) => {
        this.jobs.set(jobs);
        this.loading.set(false);
      },
      error: (error: HttpErrorResponse) => {
        this.loading.set(false);
        this.loadError.set(this.errorBody(error)?.message ?? 'Could not load jobs.');
      }
    });
  }

  selectFilter(value: string): void {
    const filter = isFilter(value) ? value : null;
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { filter },
      queryParamsHandling: 'merge'
    });
  }

  remove(job: JobDto): void {
    if (!window.confirm(`Remove job "${job.title}"? It can only be removed before it starts.`)) return;
    this.api.remove(job.id, job.version).subscribe({
      next: () => {
        this.snackBar.open('Job removed.', 'Close', { duration: 3000 });
        this.load();
      },
      error: (error: HttpErrorResponse) => {
        this.snackBar.open(this.errorBody(error)?.message ?? 'Could not remove this job.', 'Close', {
          duration: 6000
        });
        if (error.status === 409) this.load();
      }
    });
  }

  time(value: string): string {
    return value.slice(0, 5);
  }

  private errorBody(error: HttpErrorResponse): ApiErrorResponse | undefined {
    return error.error as ApiErrorResponse | undefined;
  }
}
