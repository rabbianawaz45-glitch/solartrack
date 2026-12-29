import { DatePipe } from '@angular/common';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { AfterViewInit, Component, ElementRef, OnDestroy, inject, signal, viewChild } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import * as L from 'leaflet';
import { Subscription, catchError, exhaustMap, of, tap, timer } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface CurrentLocation {
  userId: number;
  name: string;
  latitude: number | null;
  longitude: number | null;
  accuracyM: number | null;
  lastSeen: string | null;
  ageSeconds: number | null;
  isStale: boolean;
  job: { jobId: number; title: string; site: string } | null;
}

/** Above this GPS accuracy a position counts as poor (specification 8.4). */
const POOR_ACCURACY_M = 100;

@Component({
  selector: 'app-live-map-page',
  imports: [DatePipe, MatButtonModule],
  template: `
    <main>
      <h1>Live map</h1>
      <p>Refreshes every 15 seconds.</p>
      @if (error()) {
        <p class="error" role="alert">{{ error() }}</p>
        <button mat-flat-button type="button" (click)="start()">Retry</button>
      }
      <div class="layout">
        <div #map class="map"></div>
        <section>
          @if (people(); as list) {
            <h2>On duty now ({{ list.length }})</h2>
            @for (person of list; track person.userId) {
              <article [class.stale]="person.isStale">
                <strong>{{ person.name }}</strong>
                <span>{{ person.job ? person.job.title + ' · ' + person.job.site : 'No active job' }}</span>
                @if (person.lastSeen) {
                  <span>Last seen {{ person.lastSeen | date: 'HH:mm' : '+0500' }} ({{ age(person) }})</span>
                } @else {
                  <span>No position yet</span>
                }
                @if (person.isStale) { <span>Stale</span> }
                @if (isPoor(person)) { <span>Low accuracy</span> }
              </article>
            } @empty {
              <p>Nobody is on duty.</p>
            }
          } @else if (!error()) {
            <p role="status">Loading…</p>
          }
        </section>
      </div>
    </main>`,
  styles: `
    main { max-width: 1200px; margin: 0 auto; padding: 24px 16px; }
    .layout { display: flex; flex-wrap: wrap; gap: 16px; }
    .map { flex: 3 1 420px; height: 520px; border-radius: 8px; isolation: isolate; }
    section { flex: 1 1 260px; }
    article { display: grid; gap: 4px; padding: 12px; margin-bottom: 12px; border: 1px solid #ddd; border-radius: 8px; }
    .stale { color: #6b7280; }
    .error { color: #b3261e; }`
})
export class LiveMapPage implements AfterViewInit, OnDestroy {
  private readonly http = inject(HttpClient);
  private readonly container = viewChild.required<ElementRef<HTMLElement>>('map');
  readonly people = signal<CurrentLocation[] | null>(null);
  readonly error = signal('');
  private map?: L.Map;
  private readonly markers = L.layerGroup();
  private polling?: Subscription;
  private fitted = false;

  ngAfterViewInit(): void {
    this.map = L.map(this.container().nativeElement).setView([31.5204, 74.3587], 11);
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
      attribution: '© OpenStreetMap contributors'
    }).addTo(this.map);
    this.markers.addTo(this.map);
    this.start();
  }

  start(): void {
    this.polling?.unsubscribe();
    this.polling = timer(0, 15_000).pipe(
      exhaustMap(() => this.http.get<CurrentLocation[]>(`${environment.apiBaseUrl}/api/locations/current`).pipe(
        tap((list) => this.show(list)),
        catchError((error: HttpErrorResponse) => {
          this.error.set(error.error?.message ?? 'Could not load locations.');
          return of(null);
        })
      ))
    ).subscribe();
  }

  isPoor(person: CurrentLocation): boolean {
    return (person.accuracyM ?? 0) > POOR_ACCURACY_M;
  }

  age(person: CurrentLocation): string {
    const minutes = Math.floor((person.ageSeconds ?? 0) / 60);
    return minutes ? `${minutes} min ago` : 'just now';
  }

  ngOnDestroy(): void {
    this.polling?.unsubscribe();
    this.map?.remove();
  }

  private show(list: CurrentLocation[]): void {
    this.error.set('');
    this.people.set(list);
    this.markers.clearLayers();
    const points: L.LatLngTuple[] = [];
    for (const person of list) {
      if (person.latitude === null || person.longitude === null) continue;
      const point: L.LatLngTuple = [person.latitude, person.longitude];
      const label = document.createElement('span');
      // textContent, so a name is never read as HTML.
      label.textContent = person.name + (person.isStale ? ` · ${this.age(person)}` : '');
      L.circleMarker(point, {
        radius: 10,
        color: person.isStale ? '#6b7280' : '#005cbb',
        fillOpacity: this.isPoor(person) ? 0.2 : 0.9,
        opacity: this.isPoor(person) ? 0.4 : 1
      }).bindTooltip(label, { permanent: true }).addTo(this.markers);
      points.push(point);
    }
    if (!this.fitted && points.length) {
      this.map?.fitBounds(points, { padding: [40, 40], maxZoom: 14 });
      this.fitted = true;
    }
  }
}
