import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { DutyApi, MyData } from '../services/duty.api';
import { FieldMyDataPage } from './field-my-data-page';

describe('FieldMyDataPage', () => {
  const myData: MyData = {
    latestPing: {
      latitude: 31.52,
      longitude: 74.35,
      accuracyM: 8,
      recordedAt: '2025-01-02T03:04:00Z',
      receivedAt: '2025-01-02T03:04:02Z'
    },
    storedPositions: [{
      kind: 'start',
      jobId: 12,
      jobTitle: 'Panel inspection',
      occurredAt: '2025-01-02T03:00:00Z',
      latitude: 31.51,
      longitude: 74.34
    }],
    officeSees: 'The office sees only the latest position while on duty.',
    keptFor: 'Pings are deleted after 30 days.'
  };
  let api: jasmine.SpyObj<DutyApi>;

  beforeEach(() => {
    api = jasmine.createSpyObj<DutyApi>('DutyApi', ['myData']);
    TestBed.configureTestingModule({
      providers: [
        { provide: DutyApi, useValue: api },
        provideRouter([])
      ]
    });
  });

  it('shows latest ping, stored job positions, and privacy information', async () => {
    api.myData.and.returnValue(of(myData));
    const fixture = TestBed.createComponent(FieldMyDataPage);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('31.52, 74.35');
    expect(fixture.nativeElement.textContent).toContain('Panel inspection');
    expect(fixture.nativeElement.textContent).toContain(myData.officeSees);
    expect(fixture.nativeElement.textContent).toContain(myData.keptFor);
  });

  it('displays an API failure and lets the technician retry', async () => {
    api.myData.and.returnValues(
      throwError(() => ({ error: { message: 'Data unavailable.' } })),
      of(myData)
    );
    const fixture = TestBed.createComponent(FieldMyDataPage);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Data unavailable.');
    fixture.componentInstance.load();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Panel inspection');
  });
});
