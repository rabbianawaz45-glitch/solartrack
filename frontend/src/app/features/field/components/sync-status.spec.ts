import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { OfflineQueue, QueueItem } from '../../../core/offline/offline-queue';
import { SyncStatus } from './sync-status';

describe('SyncStatus', () => {
  it('shows rejection reasons and tells the technician rejected work needs resubmitting', () => {
    const item: QueueItem = {
      seq: 1,
      ownerId: 9,
      jobId: 12,
      path: 'jobs/12/start',
      body: {},
      status: 'rejected',
      reason: 'Job is no longer assigned.'
    };
    const queue = {
      items: signal([item]),
      dismiss: jasmine.createSpy('dismiss').and.resolveTo()
    };
    TestBed.configureTestingModule({
      providers: [{ provide: OfflineQueue, useValue: queue }]
    });
    const fixture = TestBed.createComponent(SyncStatus);
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Job is no longer assigned.');
    expect(fixture.nativeElement.textContent).toContain('submit the action again');
    fixture.nativeElement.querySelector('button').click();
    expect(queue.dismiss).toHaveBeenCalledOnceWith(item);
  });
});
