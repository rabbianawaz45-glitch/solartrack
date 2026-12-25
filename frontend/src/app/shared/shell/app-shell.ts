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
      <span>SolarTrack</span>
      <span class="spacer"></span>
      @if (auth.user()?.role === 'administrator') {
        <a mat-button routerLink="/office/staff">Staff</a>
      }
      <button mat-button type="button" (click)="logout()">Sign out</button>
    </mat-toolbar>
    <router-outlet />
  `,
  styles: [`
    .spacer { flex: 1 1 auto; }
    mat-toolbar { min-height: 64px; }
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
