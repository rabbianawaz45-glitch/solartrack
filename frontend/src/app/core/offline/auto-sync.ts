import { Injectable, inject } from '@angular/core';
import { AuthService } from '../auth/auth.service';
import { OfflineQueue, QueueRequest } from './offline-queue';

/** Sends queued work at start-up, when signal returns, and every 30 seconds. */
@Injectable({ providedIn: 'root' })
export class AutoSync {
  private readonly queue = inject(OfflineQueue);
  private readonly auth = inject(AuthService);
  private started = false;

  start(): void {
    if (this.started) return;
    this.started = true;
    window.addEventListener('online', () => void this.sync());
    setInterval(() => void this.sync(), 30_000);
    void this.sync();
  }

  /** Saves the action on the phone first, then tries to send it. */
  async submit(request: Omit<QueueRequest, 'ownerId'>): Promise<void> {
    await this.submitSequence([request]);
  }

  /** Persists a related sequence before starting sync, so a report is always queued before Complete/Fail. */
  async submitSequence(requests: Omit<QueueRequest, 'ownerId'>[]): Promise<void> {
    const user = this.auth.user();
    if (!user) throw new Error('Sign in first.');
    for (const request of requests) await this.queue.add({ ...request, ownerId: user.id });
    void this.sync();
  }

  async sync(): Promise<void> {
    const user = this.auth.user();
    if (!user || !this.auth.token()) return;
    await this.queue.refresh(user.id);
    if (navigator.onLine) await this.queue.flush(user.id);
  }
}
