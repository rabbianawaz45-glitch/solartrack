import { Injectable, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import { LoginRequest, LoginResponse, UserDto } from './auth.models';

interface StoredSession {
  token: string;
  expiresAtUtc: string;
  user: UserDto;
  landingPath: string;
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly storageKey = 'solartrack_session';
  private readonly initialSession = this.readSession();

  readonly user = signal<UserDto | null>(this.initialSession?.user ?? null);
  readonly token = signal<string | null>(this.initialSession?.token ?? null);

  login(request: LoginRequest): Observable<LoginResponse> {
    return this.http
      .post<LoginResponse>(`${environment.apiBaseUrl}/api/auth/login`, request)
      .pipe(tap((response) => this.storeSession(response)));
  }

  me(): Observable<UserDto> {
    return this.http.get<UserDto>(`${environment.apiBaseUrl}/api/auth/me`).pipe(
      tap((user) => {
        const session = this.readSession();
        if (session) this.storeSession({ ...session, user });
      })
    );
  }

  isAuthenticated(): boolean {
    const session = this.readSession();
    if (!session) return false;

    const expires = new Date(session.expiresAtUtc).getTime();
    if (Number.isFinite(expires) && expires <= Date.now()) {
      this.logout();
      return false;
    }
    return true;
  }

  logout(): void {
    localStorage.removeItem(this.storageKey);
    this.token.set(null);
    this.user.set(null);
  }

  getStoredLandingPath(): string | null {
    return this.readSession()?.landingPath ?? null;
  }

  private storeSession(response: LoginResponse): void {
    const session: StoredSession = {
      token: response.token,
      expiresAtUtc: response.expiresAtUtc,
      user: response.user,
      landingPath: response.landingPath
    };
    localStorage.setItem(this.storageKey, JSON.stringify(session));
    this.token.set(response.token);
    this.user.set(response.user);
  }

  private readSession(): StoredSession | null {
    const raw = localStorage.getItem(this.storageKey);
    if (!raw) return null;
    try {
      return JSON.parse(raw) as StoredSession;
    } catch {
      localStorage.removeItem(this.storageKey);
      return null;
    }
  }
}
