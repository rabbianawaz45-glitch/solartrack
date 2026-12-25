import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { ApiErrorResponse, JobDto, TechnicianDto } from '../../jobs/models/job.models';
import { pakistanToday } from '../../../shared/utils/pakistan-date';
import { PlanningApi } from '../services/planning.api';

interface TimelineJob {
  job: JobDto;
  left: number;
  width: number;
  lane: number;
}

@Component({
  selector: 'app-day-view-page',
  standalone: true,
  imports: [RouterLink, MatButtonModule, MatCardModule, MatProgressSpinnerModule],
  templateUrl: './day-view-page.html',
  styleUrl: './day-view-page.scss'
})
export class DayViewPage implements OnInit {
  private readonly api = inject(PlanningApi);

  readonly date = signal(pakistanToday());
  readonly jobs = signal<JobDto[]>([]);
  readonly technicians = signal<TechnicianDto[]>([]);
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);

  readonly range = computed(() => this.getRange());
  readonly ticks = computed(() => {
    const { start, end } = this.range();
    const values: number[] = [];
    for (let value = start; value <= end; value += 120) values.push(value);
    if (values[values.length - 1] !== end) values.push(end);
    return values;
  });

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.error.set(null);
    const date = this.date();
    forkJoin({
      jobs: this.api.jobs(date, date),
      technicians: this.api.technicians()
    }).subscribe({
      next: (result) => {
        this.jobs.set(result.jobs);
        this.technicians.set(result.technicians);
        this.loading.set(false);
      },
      error: (error: HttpErrorResponse) => {
        this.loading.set(false);
        this.error.set(this.errorBody(error)?.message ?? 'Could not load the day plan.');
      }
    });
  }

  changeDate(event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    if (!value) return;
    this.date.set(value);
    this.load();
  }

  blocksFor(technicianId: number | null): TimelineJob[] {
    const assigned = this.jobs()
      .filter((job) => job.assignedTo === technicianId)
      .sort((a, b) => this.minutes(a.windowStart) - this.minutes(b.windowStart) || a.id - b.id);
    const { start, end } = this.range();
    const laneEnds: number[] = [];
    return assigned.map((job) => {
      const jobStart = this.minutes(job.windowStart);
      const jobEnd = this.minutes(job.windowEnd);
      let lane = laneEnds.findIndex((laneEnd) => laneEnd <= jobStart);
      if (lane < 0) lane = laneEnds.length;
      laneEnds[lane] = jobEnd;

      const visibleStart = Math.max(start, jobStart);
      const visibleEnd = Math.min(end, jobEnd);
      return {
        job,
        left: ((visibleStart - start) / (end - start)) * 100,
        width: Math.max(2, ((visibleEnd - visibleStart) / (end - start)) * 100),
        lane
      };
    });
  }

  rowHeight(blocks: TimelineJob[]): number {
    return Math.max(56, (Math.max(-1, ...blocks.map((block) => block.lane)) + 1) * 54);
  }

  label(minutes: number): string {
    return `${Math.floor(minutes / 60).toString().padStart(2, '0')}:${(minutes % 60).toString().padStart(2, '0')}`;
  }

  time(value: string): string {
    return value.slice(0, 5);
  }

  private getRange(): { start: number; end: number } {
    const jobs = this.jobs();
    if (jobs.length === 0) return { start: 8 * 60, end: 18 * 60 };
    const first = Math.min(...jobs.map((job) => this.minutes(job.windowStart)));
    const last = Math.max(...jobs.map((job) => this.minutes(job.windowEnd)));
    let start = Math.floor(first / 120) * 120;
    let end = Math.ceil(last / 120) * 120;
    if (end <= start) end = Math.min(24 * 60, start + 120);
    if (end - start < 8 * 60) {
      end = Math.min(24 * 60, start + 8 * 60);
      start = Math.max(0, end - 8 * 60);
    }
    return { start, end };
  }

  private minutes(value: string): number {
    const [hours, minutes] = value.split(':').map(Number);
    return hours * 60 + minutes;
  }

  private errorBody(error: HttpErrorResponse): ApiErrorResponse | undefined {
    return error.error as ApiErrorResponse | undefined;
  }
}
