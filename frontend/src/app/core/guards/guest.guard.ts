import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from '../auth/auth.service';

/** The installed app opens on the sign-in route, so a signed-in user is sent straight on. */
export const guestGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const path = auth.isAuthenticated() ? auth.getStoredLandingPath() : null;
  return path ? inject(Router).createUrlTree([path]) : true;
};
