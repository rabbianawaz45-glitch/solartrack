import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { AutoSync } from '../../../core/offline/auto-sync';
import { FieldCache } from '../../../core/offline/field-cache';
import { JobDto } from '../../jobs/models/job.models';
import { JobsApi } from '../../jobs/services/jobs.api';
import { FieldReportPage } from './field-report-page';
import { FieldLocationService } from '../services/field-location.service';

describe('FieldReportPage', () => {
  const job = {
    id: 12,
    status: 'started',
    jobTypeId: 3
  } as JobDto;
  let jobs: jasmine.SpyObj<JobsApi>;
  let cache: jasmine.SpyObj<FieldCache>;
  let sync: jasmine.SpyObj<AutoSync>;
  let outcome: string | null;

  beforeEach(() => {
    outcome = null;
    jobs = jasmine.createSpyObj<JobsApi>('JobsApi', ['get', 'checklist']);
    jobs.get.and.returnValue(of(job));
    jobs.checklist.and.returnValue(of([
      { id: 1, label: 'Panels checked', sortOrder: 1, isRequired: true }
    ]));
    cache = jasmine.createSpyObj<FieldCache>('FieldCache', ['get', 'put']);
    cache.get.and.resolveTo([job]);
    cache.put.and.resolveTo();
    sync = jasmine.createSpyObj<AutoSync>('AutoSync', ['submit', 'submitSequence']);
    sync.submit.and.resolveTo();
    sync.submitSequence.and.resolveTo();
    TestBed.configureTestingModule({
      providers: [
        { provide: JobsApi, useValue: jobs },
        { provide: FieldCache, useValue: cache },
        { provide: AutoSync, useValue: sync },
        { provide: AuthService, useValue: { user: () => ({ id: 9 }) } },
        { provide: FieldLocationService, useValue: { capture: () => Promise.resolve(null) } },
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              paramMap: { get: () => '12' },
              queryParamMap: { get: () => outcome }
            }
          }
        }
      ]
    });
  });

  it('does not queue completion until required checklist, photo and signature are present', async () => {
    const fixture = TestBed.createComponent(FieldReportPage);
    fixture.detectChanges();
    await fixture.whenStable();

    await fixture.componentInstance.submit();

    expect(fixture.componentInstance.error()).toContain('required checklist');
    expect(sync.submitSequence).not.toHaveBeenCalled();
  });

  it('updates the cached job after queuing a completion report', async () => {
    const fixture = TestBed.createComponent(FieldReportPage);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.componentInstance.checked.set(new Set([1]));
    fixture.componentInstance.photos.set([new File(['photo'], 'proof.jpg', { type: 'image/jpeg' })]);
    fixture.componentInstance.signature.set(new Blob(['signature']));

    await fixture.componentInstance.submit();

    expect(sync.submitSequence).toHaveBeenCalled();
    expect(cache.put).toHaveBeenCalledWith(
      jasmine.stringMatching(/^field:9:jobs:/),
      [jasmine.objectContaining({ id: 12, status: 'completed' })]
    );
  });

  it('queues a failure report before the fail action and uses notes as the reason', async () => {
    outcome = 'failed';
    const fixture = TestBed.createComponent(FieldReportPage);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.componentInstance.form.controls.notes.setValue('Customer was not home.');

    await fixture.componentInstance.submit();

    expect(sync.submitSequence).toHaveBeenCalledOnceWith([
      jasmine.objectContaining({
        path: 'jobs/12/report',
        body: jasmine.objectContaining({ outcome: 'failed' })
      }),
      jasmine.objectContaining({
        path: 'jobs/12/fail',
        body: { reason: 'Customer was not home.' }
      })
    ]);
    expect(sync.submit).not.toHaveBeenCalled();
    expect(cache.put).not.toHaveBeenCalled();
  });
});
