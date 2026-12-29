import { FieldCache } from '../../../core/offline/field-cache';
import { JobDto } from '../../jobs/models/job.models';
import { cacheJobStatus } from './field-job-cache';

describe('cacheJobStatus', () => {
  const job = { id: 12, jobDate: '2025-01-02', status: 'assigned' } as JobDto;
  let cache: jasmine.SpyObj<FieldCache>;

  beforeEach(() => {
    cache = jasmine.createSpyObj<FieldCache>('FieldCache', ['get', 'put']);
    cache.put.and.resolveTo();
  });

  it('updates the job in its cached day snapshot', async () => {
    const other = { ...job, id: 13 } as JobDto;
    cache.get.and.resolveTo([job, other]);

    const updated = await cacheJobStatus(cache, 9, job, 'started');

    expect(updated.status).toBe('started');
    expect(cache.put).toHaveBeenCalledOnceWith(
      'field:9:jobs:2025-01-02',
      [updated, other]
    );
  });

  it('creates a snapshot when no cached job list exists', async () => {
    cache.get.and.resolveTo(null);

    const updated = await cacheJobStatus(cache, 9, job, 'started');

    expect(cache.put).toHaveBeenCalledOnceWith('field:9:jobs:2025-01-02', [updated]);
  });
});
