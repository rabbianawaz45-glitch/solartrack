import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { OfflineQueue, QUEUE_DB } from './offline-queue';

describe('OfflineQueue', () => {
  let queue: OfflineQueue;
  let sent: string[];
  let failures: Record<string, number>;

  const add = (jobId: number, action: string, ownerId = 1) =>
    queue.add({ ownerId, jobId, path: `jobs/${jobId}/${action}`, body: {} });
  const left = () => queue.items().map((item) => `${item.path.slice(5)}:${item.status}`);

  beforeEach(async () => {
    await new Promise((done) => (indexedDB.deleteDatabase(QUEUE_DB).onsuccess = done));
    sent = [];
    failures = {};
    const http = {
      post: (url: string) => {
        const path = url.split('/api/')[1];
        sent.push(path);
        const status = failures[path];
        return status === undefined
          ? of({})
          : throwError(() => new HttpErrorResponse({ status, error: { message: 'Not allowed' } }));
      }
    };
    TestBed.configureTestingModule({ providers: [{ provide: HttpClient, useValue: http }] });
    queue = TestBed.inject(OfflineQueue);
  });

  it('sends items in their original order and removes them', async () => {
    await add(1, 'start');
    await add(1, 'complete');
    await queue.flush(1);
    expect(sent).toEqual(['jobs/1/start', 'jobs/1/complete']);
    expect(queue.items()).toEqual([]);
  });

  it('records the time of the tap on actions and reports', async () => {
    await add(1, 'report');
    await add(1, 'complete');
    expect(queue.items()[0].body['SubmittedAt']).toBeDefined();
    expect(queue.items()[1].body['clientActionAt']).toBeDefined();
  });

  for (const status of [0, 401, 429, 500]) {
    it(`keeps everything, with the same request id, after status ${status}`, async () => {
      await add(1, 'start');
      await add(2, 'start');
      const id = queue.items()[0].body['clientRequestId'];
      failures['jobs/1/start'] = status;
      await queue.flush(1);
      expect(sent).toEqual(['jobs/1/start']);
      expect(left()).toEqual(['1/start:pending', '2/start:pending']);
      expect(queue.items()[0].body['clientRequestId']).toBe(id);
    });
  }

  it('rejects the failed job and its later steps, and carries on with other jobs', async () => {
    await add(1, 'start');
    await add(2, 'start');
    await add(1, 'complete');
    failures['jobs/1/start'] = 409;
    await queue.flush(1);
    expect(sent).toEqual(['jobs/1/start', 'jobs/2/start']);
    expect(left()).toEqual(['1/start:rejected', '1/complete:rejected']);
    expect(queue.items().map((item) => item.reason))
      .toEqual(['Not allowed', 'An earlier step for this job was rejected']);
  });

  it('does not send another technician’s items', async () => {
    await add(1, 'start', 2);
    await queue.flush(1);
    expect(sent).toEqual([]);
  });
});
