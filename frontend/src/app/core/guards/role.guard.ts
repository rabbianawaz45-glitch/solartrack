import { HttpErrorResponse } from '@angular/common/http';
import { inject } from '@angular/core';
import { CanMatchFn, Router } from '@angular/router';
import { catchError, map, of } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { UserRole } from '../auth/auth.models';

export function roleGuard(allowedRoles: UserRole[]): CanMatchFn {
  return () => {
    const auth = inject(AuthService);
    const router = inject(Router);

    const decide = (role: UserRole) =>
      allowedRoles.includes(role) ? true : router.createUrlTree([auth.getStoredLandingPath() || '/login']);

    return auth.me().pipe(
      map((user) => decide(user.role)),
      catchError((error: HttpErrorResponse) => {
        // No signal or server trouble is not a sign-out: use the saved role so the field app
        // opens offline. The server still checks every request that reaches it.
        const saved = auth.user();
        const rejected = error.status >= 400 && error.status < 500;
        return of(!rejected && saved && auth.isAuthenticated()
          ? decide(saved.role)
          : router.createUrlTree(['/login']));
      })
    );
  };
}
