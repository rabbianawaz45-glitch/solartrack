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
import { addCalendarDays, mondayOfWeek, weekDates, weekDayLabel } from '../utils/planning-dates';

@Component({
  selector: 'app-week-view-page',
  standalone: true,
  imports: [RouterLink, MatButtonModule, MatCardModule, MatProgressSpinnerModule],
  templateUrl: './week-view-page.html',
  styleUrl: './week-view-page.scss'
})
export class WeekViewPage implements OnInit {
  private readonly api = inject(PlanningApi);

  readonly monday = signal(mondayOfWeek(pakistanToday()));
  readonly dates = computed(() => weekDates(this.monday()));
  readonly jobs = signal<JobDto[]>([]);
  readonly technicians = signal<TechnicianDto[]>([]);
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.error.set(null);
    const from = this.monday();
    const to = addCalendarDays(from, 6);
    forkJoin({
      jobs: this.api.jobs(from, to),
      technicians: this.api.technicians()
    }).subscribe({
      next: (result) => {
        this.jobs.set(result.jobs);
        this.technicians.set(result.technicians);
        this.loading.set(false);
      },
      error: (error: HttpErrorResponse) => {
        this.loading.set(false);
        this.error.set(this.errorBody(error)?.message ?? 'Could not load the week plan.');
      }
    });
  }

  changeWeek(event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    if (!value) return;
    this.monday.set(mondayOfWeek(value));
    this.load();
  }

  moveWeek(offset: number): void {
    this.monday.update((date) => addCalendarDays(date, offset * 7));
    this.load();
  }

  jobsFor(date: string, technicianId: number | null): JobDto[] {
    return this.jobs()
      .filter((job) => job.jobDate === date && job.assignedTo === technicianId)
      .sort((a, b) => a.windowStart.localeCompare(b.windowStart) || a.id - b.id);
  }

  dayLabel(date: string): string {
    return weekDayLabel(date);
  }

  time(value: string): string {
    return value.slice(0, 5);
  }

  private errorBody(error: HttpErrorResponse): ApiErrorResponse | undefined {
    return error.error as ApiErrorResponse | undefined;
  }
}
