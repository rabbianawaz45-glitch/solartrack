using Dapper;
using SolarTrack.Api.Infrastructure;
using SolarTrack.Api.Models;

namespace SolarTrack.Api.Repositories;

public class DutyRepository : IDutyRepository
{
    private const string SessionColumns = "id, user_id, started_at, ended_at, end_reason";
    private readonly IDbConnectionFactory _db;

    public DutyRepository(IDbConnectionFactory db) { _db = db; }

    public async Task<DutySessionRecord?> GetOpenAsync(int userId)
    {
        await using var connection = await _db.OpenAsync();
        return await connection.QueryFirstOrDefaultAsync<DutySessionRecord>(
            $"SELECT {SessionColumns} FROM duty_sessions WHERE user_id = @UserId AND ended_at IS NULL",
            new { UserId = userId });
    }

    public async Task<DutySessionRecord?> GetCoveringAsync(int userId, DateTime atUtc, TimeSpan tolerance)
    {
        // A session covers a moment when it had started (a little early is accepted, the phone clock may be slightly
        // behind the server) and had not ended yet.
        await using var connection = await _db.OpenAsync();
        return await connection.QueryFirstOrDefaultAsync<DutySessionRecord>(
            $@"SELECT {SessionColumns} FROM duty_sessions
               WHERE user_id = @UserId AND started_at <= @Latest AND (ended_at IS NULL OR ended_at >= @At)
               ORDER BY started_at DESC LIMIT 1",
            new { UserId = userId, At = atUtc, Latest = atUtc.Add(tolerance) });
    }

    public async Task<DutySessionRecord> StartOrReplaceAsync(int userId, DateTime nowUtc)
    {
        await using var connection = await _db.OpenAsync();
        await using var tx = await connection.BeginTransactionAsync();

        // Starting duty while a session is open ends the old one (for example after a lost phone).
        await connection.ExecuteAsync(
            @"UPDATE duty_sessions SET ended_at = GREATEST(@Now, started_at), end_reason = 'replaced'
              WHERE user_id = @UserId AND ended_at IS NULL",
            new { UserId = userId, Now = nowUtc }, tx);

        var id = await connection.ExecuteScalarAsync<int>(
            @"INSERT INTO duty_sessions (user_id, started_at) VALUES (@UserId, @Now);
              SELECT LAST_INSERT_ID();",
            new { UserId = userId, Now = nowUtc }, tx);

        await tx.CommitAsync();
        return new DutySessionRecord { Id = id, UserId = userId, StartedAt = nowUtc };
    }

    public async Task<bool> EndOpenAsync(int userId, DateTime endedAtUtc, string reason)
    {
        await using var connection = await _db.OpenAsync();
        var rows = await connection.ExecuteAsync(
            @"UPDATE duty_sessions SET ended_at = GREATEST(@EndedAt, started_at), end_reason = @Reason
              WHERE user_id = @UserId AND ended_at IS NULL",
            new { UserId = userId, EndedAt = endedAtUtc, Reason = reason });
        return rows > 0;
    }

    public async Task<int> CountOpenJobsForDateAsync(int userId, DateOnly date)
    {
        await using var connection = await _db.OpenAsync();
        return await connection.ExecuteScalarAsync<int>(
            @"SELECT COUNT(*) FROM jobs
              WHERE assigned_to = @UserId AND job_date = @Date AND status IN ('assigned','started') AND is_deleted = 0",
            new { UserId = userId, Date = date });
    }

    public async Task<int> CountOpenJobsBeforeAsync(int userId, DateOnly date)
    {
        await using var connection = await _db.OpenAsync();
        return await connection.ExecuteScalarAsync<int>(
            @"SELECT COUNT(*) FROM jobs
              WHERE assigned_to = @UserId AND job_date < @Date AND status IN ('assigned','started') AND is_deleted = 0",
            new { UserId = userId, Date = date });
    }

    public async Task InsertPingAsync(int userId, int sessionId, double latitude, double longitude, double accuracyM,
        DateTime recordedAtUtc, DateTime receivedAtUtc, bool clockFlagged)
    {
        await using var connection = await _db.OpenAsync();
        await connection.ExecuteAsync(
            @"INSERT INTO location_pings
                (user_id, duty_session_id, latitude, longitude, accuracy_m, recorded_at, received_at, clock_flagged)
              VALUES (@UserId, @SessionId, @Latitude, @Longitude, @AccuracyM, @RecordedAt, @ReceivedAt, @ClockFlagged)",
            new
            {
                UserId = userId, SessionId = sessionId,
                Latitude = Math.Round(latitude, 6), Longitude = Math.Round(longitude, 6),
                AccuracyM = Math.Round(accuracyM, 1),
                RecordedAt = recordedAtUtc, ReceivedAt = receivedAtUtc, ClockFlagged = clockFlagged
            });
    }

    public async Task<IReadOnlyList<CurrentLocationRow>> ListCurrentAsync()
    {
        // One row per open duty session: the latest ping (if any) and the Started job the technician is on (if any).
        await using var connection = await _db.OpenAsync();
        var rows = await connection.QueryAsync<CurrentLocationRow>(
            @"SELECT u.id AS user_id, u.name, ds.id AS session_id, ds.started_at AS session_started_at,
                     p.latitude, p.longitude, p.accuracy_m, p.received_at,
                     j.id AS job_id, j.title AS job_title, c.name AS job_site
              FROM duty_sessions ds
              JOIN users u ON u.id = ds.user_id
              LEFT JOIN location_pings p ON p.id = (
                    SELECT p2.id FROM location_pings p2
                    WHERE p2.duty_session_id = ds.id
                    ORDER BY p2.received_at DESC, p2.id DESC LIMIT 1)
              LEFT JOIN jobs j ON j.id = (
                    SELECT j2.id FROM jobs j2
                    WHERE j2.assigned_to = ds.user_id AND j2.status = 'started' AND j2.is_deleted = 0
                    ORDER BY j2.started_at DESC, j2.id DESC LIMIT 1)
              LEFT JOIN sites s ON s.id = j.site_id
              LEFT JOIN customers c ON c.id = s.customer_id
              WHERE ds.ended_at IS NULL
              ORDER BY u.name, u.id");
        return rows.ToList();
    }

    public async Task<PingRecord?> GetLatestPingAsync(int userId)
    {
        await using var connection = await _db.OpenAsync();
        return await connection.QueryFirstOrDefaultAsync<PingRecord>(
            @"SELECT latitude, longitude, accuracy_m, recorded_at, received_at FROM location_pings
              WHERE user_id = @UserId ORDER BY received_at DESC, id DESC LIMIT 1",
            new { UserId = userId });
    }

    public async Task<IReadOnlyList<StoredPositionDto>> ListStoredPositionsAsync(int userId)
    {
        // The positions kept as proof of the visit: at each Start the technician made and at each report they submitted.
        await using var connection = await _db.OpenAsync();
        var rows = await connection.QueryAsync<StoredPositionDto>(
            @"SELECT 'start' AS kind, h.job_id, j.title AS job_title, h.client_action_at AS occurred_at,
                     h.arrival_latitude AS latitude, h.arrival_longitude AS longitude
              FROM job_status_history h JOIN jobs j ON j.id = h.job_id
              WHERE h.changed_by = @UserId AND h.new_status = 'started' AND h.arrival_latitude IS NOT NULL
              UNION ALL
              SELECT 'report' AS kind, r.job_id, j.title AS job_title, r.submitted_at AS occurred_at,
                     r.submitted_latitude AS latitude, r.submitted_longitude AS longitude
              FROM job_reports r JOIN jobs j ON j.id = r.job_id
              WHERE r.submitted_by = @UserId AND r.submitted_latitude IS NOT NULL
              ORDER BY occurred_at DESC",
            new { UserId = userId });
        return rows.ToList();
    }

    public async Task<int> CloseExpiredSessionsAsync(DateTime nowUtc, int maxHours)
    {
        await using var connection = await _db.OpenAsync();
        return await connection.ExecuteAsync(
            @"UPDATE duty_sessions
              SET ended_at = LEAST(@Now, DATE_ADD(started_at, INTERVAL @Hours HOUR)), end_reason = 'timeout'
              WHERE ended_at IS NULL AND started_at < DATE_SUB(@Now, INTERVAL @Hours HOUR)",
            new { Now = nowUtc, Hours = maxHours });
    }

    public async Task<int> DeletePingsOlderThanAsync(DateTime cutoffUtc)
    {
        await using var connection = await _db.OpenAsync();
        return await connection.ExecuteAsync(
            "DELETE FROM location_pings WHERE received_at < @Cutoff", new { Cutoff = cutoffUtc });
    }

    public async Task<int> DeleteSessionsOlderThanAsync(DateTime cutoffUtc)
    {
        // Only ended sessions with no pings left (pings are deleted after 30 days, long before this).
        await using var connection = await _db.OpenAsync();
        return await connection.ExecuteAsync(
            @"DELETE FROM duty_sessions
              WHERE ended_at IS NOT NULL AND ended_at < @Cutoff
                AND NOT EXISTS (SELECT 1 FROM location_pings p WHERE p.duty_session_id = duty_sessions.id)",
            new { Cutoff = cutoffUtc });
    }
}
