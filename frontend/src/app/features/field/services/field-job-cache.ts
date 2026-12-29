import { FieldCache } from '../../../core/offline/field-cache';
import { JobDto, JobStatus } from '../../jobs/models/job.models';

export async function cacheJobStatus(
  cache: FieldCache,
  userId: number,
  job: JobDto,
  status: JobStatus
): Promise<JobDto> {
  const updated = { ...job, status };
  const key = `field:${userId}:jobs:${job.jobDate}`;
  const jobs = await cache.get<JobDto[]>(key) ?? [];
  await cache.put(key, jobs.some((item) => item.id === job.id)
    ? jobs.map((item) => item.id === job.id ? updated : item)
    : [...jobs, updated]);
  return updated;
}
