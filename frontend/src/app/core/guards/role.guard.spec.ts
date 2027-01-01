import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { Observable, firstValueFrom, throwError } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { roleGuard } from './role.guard';

describe('roleGuard when the server cannot be used', () => {
  function run(status: number) {
    TestBed.configureTestingModule({
      providers: [
        { provide: Router, useValue: { createUrlTree: (commands: string[]) => commands[0] } },
        { provide: AuthService, useValue: {
          me: () => throwError(() => new HttpErrorResponse({ status })),
          user: () => ({ id: 1, role: 'field_staff' }),
          isAuthenticated: () => true,
          getStoredLandingPath: () => '/field/jobs'
        } }
      ]
    });
    const result = TestBed.runInInjectionContext(() => roleGuard(['field_staff'])({}, []));
    return firstValueFrom(result as Observable<unknown>);
  }

  for (const status of [0, 504]) {
    it(`keeps a signed-in technician in the app after status ${status}`, async () => {
      expect(await run(status)).toBeTrue();
    });
  }

  it('still sends a rejected sign-in to the login page', async () => {
    expect(await run(401)).toBe('/login');
  });
});
