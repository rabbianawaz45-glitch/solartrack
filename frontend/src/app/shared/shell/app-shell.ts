import { Component, OnInit, inject } from '@angular/core';
import { Router, RouterLink, RouterOutlet } from '@angular/router';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatButtonModule } from '@angular/material/button';
import { AuthService } from '../../core/auth/auth.service';

@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, MatToolbarModule, MatButtonModule],
  template: `
    <mat-toolbar color="primary">
      <span class="brand">SolarTrack</span>
      @if (auth.user()?.role !== 'field_staff') {
        <nav aria-label="Office navigation">
          <a mat-button routerLink="/office/dashboard">Dashboard</a>
          <a mat-button routerLink="/office/jobs">Jobs</a>
          <a mat-button routerLink="/office/day-view">Day view</a>
          <a mat-button routerLink="/office/week-view">Week view</a>
          <a mat-button routerLink="/office/map">Live map</a>
          <a mat-button routerLink="/office/customers-sites">Customers and sites</a>
          @if (auth.user()?.role === 'administrator') {
            <a mat-button routerLink="/office/staff">Staff</a>
          }
        </nav>
      } @else {
        <nav class="field-nav" aria-label="Field navigation">
          <a mat-button routerLink="/field/jobs">Today's jobs</a>
          <a mat-button routerLink="/field/my-data">My location data</a>
        </nav>
      }
      <span class="spacer"></span>
      <button mat-button type="button" (click)="logout()">Sign out</button>
    </mat-toolbar>
    <router-outlet />
  `,
  styles: [`
    .spacer { flex: 1 1 auto; }
    mat-toolbar { min-height: 64px; }
    .brand { color: inherit; text-decoration: none; font-weight: 700; margin-right: 20px; }
    nav { display: flex; align-items: center; gap: 2px; }
    @media (max-width: 860px) { mat-toolbar { overflow-x: auto; } nav { min-width: max-content; } .field-nav { min-width: max-content; } }
  `]
})
export class AppShell implements OnInit {
  readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  ngOnInit(): void {
    this.auth.me().subscribe();
  }

  logout(): void {
    this.auth.logout();
    void this.router.navigate(['/login']);
  }
}
