import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError, timeout, TimeoutError } from 'rxjs';
import { AuthService } from '../auth/auth.service';

const LOAD_TIMEOUT_MS = 30_000;

export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const token = auth.token();

  const authenticatedRequest = token
    ? request.clone({ setHeaders: { Authorization: `Bearer ${token}` } })
    : request;

  const response = next(authenticatedRequest);
  // Only page data gets a time limit. Saves and file downloads can safely take longer.
  const limited =
    request.method === 'GET' && request.responseType !== 'blob'
      ? response.pipe(timeout(LOAD_TIMEOUT_MS))
      : response;

  return limited.pipe(
    catchError((error) => {
      if (error instanceof TimeoutError) {
        return throwError(() => new HttpErrorResponse({
          status: 0,
          url: request.url,
          error: { message: 'The server took too long to respond. Please try again.', fieldErrors: [] }
        }));
      }
      if (error.status === 401) {
        auth.logout();
        void router.navigate(['/login']);
      }
      return throwError(() => error);
    })
  );
};
