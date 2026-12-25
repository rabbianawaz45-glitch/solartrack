import { inject } from '@angular/core';
import { CanMatchFn, Router } from '@angular/router';
import { catchError, map, of } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { UserRole } from '../auth/auth.models';

export function roleGuard(allowedRoles: UserRole[]): CanMatchFn {
  return () => {
    const auth = inject(AuthService);
    const router = inject(Router);

    return auth.me().pipe(
      map((user) => {
        if (allowedRoles.includes(user.role)) return true;
        return router.createUrlTree([auth.getStoredLandingPath() || '/login']);
      }),
      catchError(() => of(router.createUrlTree(['/login'])))
    );
  };
}
