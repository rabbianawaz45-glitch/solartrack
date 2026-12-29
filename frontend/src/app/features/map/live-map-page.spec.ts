import { HttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { LiveMapPage } from './live-map-page';

describe('LiveMapPage', () => {
  it('lists on-duty technicians with stale, accuracy and job information', async () => {
    const person = { userId: 1, name: 'Technician A', latitude: 31.5, longitude: 74.3, accuracyM: 250,
      lastSeen: '2026-12-29T05:00:00Z', ageSeconds: 240, isStale: true, job: null };
    TestBed.configureTestingModule({
      providers: [{ provide: HttpClient, useValue: { get: () => of([person]) } }]
    });
    const fixture = TestBed.createComponent(LiveMapPage);
    fixture.detectChanges();
    await new Promise((done) => setTimeout(done, 50));
    fixture.detectChanges();

    const text = (fixture.nativeElement as HTMLElement).textContent!;
    for (const expected of ['On duty now (1)', 'No active job', '4 min ago', 'Stale', 'Low accuracy']) {
      expect(text).toContain(expected);
    }
    fixture.destroy();
  });
});
