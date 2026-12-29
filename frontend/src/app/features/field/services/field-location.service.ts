import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { DutyApi, LocationPingRequest } from './duty.api';

export interface CapturedPosition {
  latitude: number;
  longitude: number;
  accuracyM: number;
}

@Injectable({ providedIn: 'root' })
export class FieldLocationService {
  private readonly dutyApi = inject(DutyApi);
  private active = false;
  private intervalId?: number;

  readonly error = signal('');

  isOnDuty(): boolean {
    return this.active;
  }

  start(): void {
    if (this.active) return;
    this.active = true;
    this.error.set('');
    void this.sendPing();
    this.intervalId = window.setInterval(() => void this.sendPing(), 30_000);
  }

  stop(): void {
    this.active = false;
    if (this.intervalId !== undefined) {
      window.clearInterval(this.intervalId);
      this.intervalId = undefined;
    }
    this.error.set('');
  }

  async capture(): Promise<CapturedPosition | null> {
    if (!this.active) return null;
    if (!navigator.geolocation) {
      this.error.set('Location is unavailable in this browser.');
      return null;
    }

    return new Promise((resolve) => {
      navigator.geolocation.getCurrentPosition(
        (position) => {
          resolve({
            latitude: position.coords.latitude,
            longitude: position.coords.longitude,
            accuracyM: position.coords.accuracy
          });
        },
        () => {
          if (this.active) this.error.set('Location could not be read. You can continue without it.');
          resolve(null);
        },
        { enableHighAccuracy: true, maximumAge: 0, timeout: 10_000 }
      );
    });
  }

  private async sendPing(): Promise<void> {
    if (!this.active || !navigator.onLine) return;
    const position = await this.capture();
    if (!this.active || !position) return;

    const ping: LocationPingRequest = {
      ...position,
      recordedAt: new Date().toISOString()
    };
    try {
      await firstValueFrom(this.dutyApi.ping(ping));
      this.error.set('');
    } catch {
      if (this.active) this.error.set('The latest location update could not be sent; it was not queued.');
    }
  }
}
