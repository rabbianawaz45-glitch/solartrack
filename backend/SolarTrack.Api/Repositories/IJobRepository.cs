using SolarTrack.Api.Models;

namespace SolarTrack.Api.Repositories;

public interface IJobRepository
{
    /// <summary>One job that has not been removed, or null.</summary>
    Task<JobDto?> GetAsync(int id);
    Task<IReadOnlyList<JobDto>> QueryAsync(JobQuery query, TimeContext time);
    /// <summary>A technician's jobs for one date, in the order they should be done.</summary>
    Task<IReadOnlyList<JobDto>> ListForTechnicianAsync(int userId, DateOnly date, bool includeEarlierStarted);
    /// <summary>Inserts the job and its first history rows in one transaction; returns the new id.</summary>
    Task<int> InsertAsync(NewJob job);
    /// <summary>
    /// Updates the job only if its version still matches and inserts the history rows, all in one transaction.
    /// </summary>
    Task<ChangeResult> ApplyChangeAsync(JobChange change);
    Task<HistoryRow?> FindHistoryByRequestAsync(string clientRequestId);
    Task<IReadOnlyList<HistoryEntryDto>> ListHistoryAsync(int jobId);
    /// <summary>The technician's other jobs that day whose window overlaps the given one.</summary>
    Task<IReadOnlyList<JobDto>> FindOverlapsAsync(int technicianId, DateOnly date, TimeOnly start, TimeOnly end, int excludeJobId);
}
