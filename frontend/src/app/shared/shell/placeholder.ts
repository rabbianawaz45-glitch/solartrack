import { Component, inject } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { MatCardModule } from '@angular/material/card';

@Component({
  selector: 'app-placeholder',
  imports: [MatCardModule],
  template: `
    <main class="placeholder">
      <mat-card>
        <mat-card-title>{{ title }}</mat-card-title>
      </mat-card>
    </main>
  `,
  styles: [`
    .placeholder { padding: 24px; }
    mat-card { min-height: 160px; }
  `]
})
export class Placeholder {
  private readonly route = inject(ActivatedRoute);
  readonly title = (this.route.snapshot.data['title'] as string) || 'SolarTrack';
}
