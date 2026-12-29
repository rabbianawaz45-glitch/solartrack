import { HttpErrorResponse } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { DutyApi, MyData } from '../services/duty.api';

@Component({
  selector: 'app-field-my-data-page',
  standalone: true,
  imports: [DatePipe, RouterLink, MatButtonModule, MatCardModule, MatProgressSpinnerModule],
  template: `
    <main class="page">
      <a mat-button routerLink="/field/jobs">← Today's jobs</a>
      <header><h1>My location data</h1><p>Review the location information SolarTrack holds about you.</p></header>

      @if (loading()) {
        <div class="state"><mat-spinner diameter="36"></mat-spinner><span>Loading your data…</span></div>
      } @else if (error()) {
        <mat-card class="state">
          <p role="alert">{{ error() }}</p>
          <button mat-stroked-button type="button" (click)="load()">Retry</button>
        </mat-card>
      } @else if (data(); as current) {
        <mat-card class="section">
          <h2>Latest duty location</h2>
          @if (current.latestPing; as ping) {
            <p>Recorded {{ ping.recordedAt | date:'medium':'+0500' }}</p>
            <p>Received by SolarTrack {{ ping.receivedAt | date:'medium':'+0500' }}</p>
            <p class="coordinates">{{ ping.latitude }}, {{ ping.longitude }}</p>
            <p>Accuracy: {{ ping.accuracyM }} m</p>
          } @else {
            <p>No duty location has been recorded yet.</p>
          }
        </mat-card>

        <mat-card class="section">
          <h2>Visit locations saved with jobs</h2>
          @if (current.storedPositions.length === 0) {
            <p>No Start or report locations have been saved.</p>
          } @else {
            <ul>
              @for (position of current.storedPositions; track $index) {
                <li>
                  <a [routerLink]="['/field/jobs', position.jobId]">{{ position.jobTitle }}</a>
                  <span>{{ position.kind === 'start' ? 'Job start' : 'Report submitted' }} ·
                    {{ position.occurredAt | date:'medium':'+0500' }}</span>
                  <span class="coordinates">{{ position.latitude }}, {{ position.longitude }}</span>
                </li>
              }
            </ul>
          }
        </mat-card>

        <mat-card class="section privacy">
          <h2>What the office can see</h2>
          <p>{{ current.officeSees }}</p>
          <h2>How long it is kept</h2>
          <p>{{ current.keptFor }}</p>
        </mat-card>
      }
    </main>
  `,
  styles: [`
    .page { max-width: 760px; margin: auto; padding: 16px 14px 32px; }
    header { margin: 12px 0 20px; } h1 { margin-bottom: 4px; } p { font-size: 16px; }
    .section { padding: 18px; margin-bottom: 14px; }
    h2 { font-size: 18px; margin: 0 0 12px; }
    .coordinates { font-family: monospace; overflow-wrap: anywhere; }
    ul { list-style: none; padding: 0; margin: 0; }
    li { display: grid; gap: 6px; border-top: 1px solid #eaecf0; padding: 14px 0; }
    li a { font-weight: 600; }
    .privacy { background: #f8fafc; }
    .state { min-height: 120px; padding: 20px; display: flex; align-items: center; gap: 12px; }
    button, a[mat-button] { min-height: 48px; }
  `]
})
export class FieldMyDataPage implements OnInit {
  private readonly api = inject(DutyApi);

  readonly data = signal<MyData | null>(null);
  readonly loading = signal(true);
  readonly error = signal('');

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.error.set('');
    this.api.myData().subscribe({
      next: (data) => {
        this.data.set(data);
        this.loading.set(false);
      },
      error: (error: HttpErrorResponse) => {
        this.error.set((error.error as { message?: string } | null)?.message ?? 'Could not load your location data.');
        this.loading.set(false);
      }
    });
  }
}
