using SolarTrack.Api.Models;

namespace SolarTrack.Api.Repositories;

public interface IDutyRepository
{
    Task<DutySessionRecord?> GetOpenAsync(int userId);
    /// <summary>The session that was open at the given moment (used to check a Start that was queued offline).</summary>
    Task<DutySessionRecord?> GetCoveringAsync(int userId, DateTime atUtc, TimeSpan tolerance);
    /// <summary>Closes any open session (end_reason 'replaced') and opens a new one, in one transaction.</summary>
    Task<DutySessionRecord> StartOrReplaceAsync(int userId, DateTime nowUtc);
    /// <summary>Ends the open session. Returns false when there was none (that is still success for the caller).</summary>
    Task<bool> EndOpenAsync(int userId, DateTime endedAtUtc, string reason);
    Task<int> CountOpenJobsForDateAsync(int userId, DateOnly date);
    Task<int> CountOpenJobsBeforeAsync(int userId, DateOnly date);

    Task InsertPingAsync(int userId, int sessionId, double latitude, double longitude, double accuracyM,
        DateTime recordedAtUtc, DateTime receivedAtUtc, bool clockFlagged);
    Task<IReadOnlyList<CurrentLocationRow>> ListCurrentAsync();
    Task<PingRecord?> GetLatestPingAsync(int userId);
    Task<IReadOnlyList<StoredPositionDto>> ListStoredPositionsAsync(int userId);

    // ---- scheduled maintenance ----
    Task<int> CloseExpiredSessionsAsync(DateTime nowUtc, int maxHours);
    Task<int> DeletePingsOlderThanAsync(DateTime cutoffUtc);
    Task<int> DeleteSessionsOlderThanAsync(DateTime cutoffUtc);
}
