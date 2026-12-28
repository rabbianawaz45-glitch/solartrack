using Dapper;
using MySqlConnector;
using SolarTrack.Api.Infrastructure;
using SolarTrack.Api.Models;

namespace SolarTrack.Api.Repositories;

public class JobRepository : IJobRepository
{
    private const string Select = @"
        SELECT j.id, j.title, j.description, j.site_id, s.address AS site_address,
               s.latitude AS site_latitude, s.longitude AS site_longitude,
               c.id AS customer_id, c.name AS customer_name, c.phone AS customer_phone,
               j.job_type_id, jt.name AS job_type_name,
               j.job_date, j.window_start, j.window_end, j.priority,
               j.assigned_to, u.name AS assigned_to_name,
               j.status, j.version, j.created_by, j.started_at, j.completed_at, j.follow_up_of,
               r.outcome AS report_outcome
        FROM jobs j
        JOIN sites s ON s.id = j.site_id
        JOIN customers c ON c.id = s.customer_id
        JOIN job_types jt ON jt.id = j.job_type_id
        LEFT JOIN users u ON u.id = j.assigned_to
        LEFT JOIN job_reports r ON r.job_id = j.id";

    private const string OrderByPlanner =
        " ORDER BY j.job_date, j.window_start, FIELD(j.priority, 'high', 'normal', 'low'), j.id";

    private const string InsertHistory = @"
        INSERT INTO job_status_history
          (job_id, old_status, new_status, changed_by, assigned_to, reason, old_job_date, new_job_date, change_note,
           arrival_distance_m, arrival_latitude, arrival_longitude, arrival_accuracy_m, arrival_flagged,
           client_action_at, received_at, clock_flagged, client_request_id)
        VALUES
          (@JobId, @OldStatus, @NewStatus, @ChangedBy, @AssignedTo, @Reason, @OldJobDate, @NewJobDate, @ChangeNote,
           @ArrivalDistanceM, @ArrivalLatitude, @ArrivalLongitude, @ArrivalAccuracyM, @ArrivalFlagged,
           @ClientActionAt, @ReceivedAt, @ClockFlagged, @ClientRequestId)";

    private readonly IDbConnectionFactory _db;

    public JobRepository(IDbConnectionFactory db) { _db = db; }

    public async Task<JobDto?> GetAsync(int id)
    {
        await using var connection = await _db.OpenAsync();
        return await connection.QuerySingleOrDefaultAsync<JobDto>(
            Select + " WHERE j.id = @Id AND j.is_deleted = 0", new { Id = id });
    }

    public async Task<IReadOnlyList<JobDto>> QueryAsync(JobQuery query, TimeContext time)
    {
        var conditions = new List<string> { "j.is_deleted = 0" };
        var parameters = new DynamicParameters();
        parameters.Add("Today", time.Today);
        parameters.Add("NowLocal", time.NowLocal);
        parameters.Add("AtRiskCutoff", time.AtRiskCutoff);
        parameters.Add("DayStartUtc", time.DayStartUtc);
        parameters.Add("DayEndUtc", time.DayEndUtc);

        if (query.From != null) { conditions.Add("j.job_date >= @From"); parameters.Add("From", query.From.Value); }
        if (query.To != null) { conditions.Add("j.job_date <= @To"); parameters.Add("To", query.To.Value); }
        if (query.TechnicianId != null) { conditions.Add("j.assigned_to = @TechnicianId"); parameters.Add("TechnicianId", query.TechnicianId.Value); }

        // Statuses: only the five known names are used, each as its own parameter.
        var statuses = (query.Status ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => s.ToLowerInvariant())
            .Where(s => Services.JobStatus.All.Contains(s))
            .Distinct()
            .ToList();
        if (statuses.Count > 0)
        {
            var names = new List<string>();
            for (var i = 0; i < statuses.Count; i++)
            {
                names.Add("@Status" + i);
                parameters.Add("Status" + i, statuses[i]);
            }
            conditions.Add("j.status IN (" + string.Join(",", names) + ")");
        }

        var filter = JobFilters.For(query.Filter);
        if (filter != null) conditions.Add("(" + filter + ")");

        await using var connection = await _db.OpenAsync();
        var rows = await connection.QueryAsync<JobDto>(
            Select + " WHERE " + string.Join(" AND ", conditions) + OrderByPlanner, parameters);
        return rows.ToList();
    }

    public async Task<IReadOnlyList<JobDto>> ListForTechnicianAsync(int userId, DateOnly date, bool includeEarlierStarted)
    {
        // Order: window start first, then priority (high, normal, low), then job id.
        await using var connection = await _db.OpenAsync();
        var rows = await connection.QueryAsync<JobDto>(
            Select + @" WHERE j.is_deleted = 0 AND j.assigned_to = @UserId
                          AND (j.job_date = @Date OR (@IncludeEarlier = 1 AND j.status = 'started' AND j.job_date < @Date))
                        ORDER BY j.job_date, j.window_start, FIELD(j.priority, 'high', 'normal', 'low'), j.id",
            new { UserId = userId, Date = date, IncludeEarlier = includeEarlierStarted ? 1 : 0 });
        return rows.ToList();
    }

    public async Task<int> InsertAsync(NewJob job)
    {
        await using var connection = await _db.OpenAsync();
        await using var tx = await connection.BeginTransactionAsync();

        var id = await connection.ExecuteScalarAsync<int>(
            @"INSERT INTO jobs (title, description, site_id, job_type_id, job_date, window_start, window_end,
                                priority, assigned_to, status, version, created_by, follow_up_of)
              VALUES (@Title, @Description, @SiteId, @JobTypeId, @JobDate, @WindowStart, @WindowEnd,
                      @Priority, @AssignedTo, @Status, 1, @CreatedBy, @FollowUpOf);
              SELECT LAST_INSERT_ID();",
            job, tx);

        foreach (var row in job.History)
        {
            row.JobId = id;
            await connection.ExecuteAsync(InsertHistory, row, tx);
        }

        await tx.CommitAsync();
        return id;
    }

    public async Task<ChangeResult> ApplyChangeAsync(JobChange change)
    {
        await using var connection = await _db.OpenAsync();
        await using var tx = await connection.BeginTransactionAsync();
        try
        {
            // The update succeeds only if nobody changed the job since it was read (section 8.3).
            var rows = await connection.ExecuteAsync(
                @"UPDATE jobs
                  SET title = @Title, description = @Description, job_type_id = @JobTypeId,
                      job_date = @JobDate, window_start = @WindowStart, window_end = @WindowEnd,
                      priority = @Priority, assigned_to = @AssignedTo, status = @Status,
                      started_at = @StartedAt, completed_at = @CompletedAt,
                      is_deleted = @IsDeleted, deleted_by = @DeletedBy, deleted_at = @DeletedAt,
                      version = version + 1, updated_at = UTC_TIMESTAMP(3)
                  WHERE id = @Id AND version = @ExpectedVersion AND is_deleted = 0",
                change, tx);

            if (rows == 0)
            {
                await tx.RollbackAsync();
                return ChangeResult.VersionConflict;
            }

            foreach (var row in change.History)
            {
                row.JobId = change.Id;
                await connection.ExecuteAsync(InsertHistory, row, tx);
            }

            await tx.CommitAsync();
            return ChangeResult.Ok;
        }
        catch (MySqlException ex) when (ex.ErrorCode == MySqlErrorCode.DuplicateKeyEntry &&
                                        ex.Message.Contains("uq_history_client_request"))
        {
            // The same client request id arrived twice at the same moment: the first one won.
            await tx.RollbackAsync();
            return ChangeResult.DuplicateRequest;
        }
    }

    public async Task<HistoryRow?> FindHistoryByRequestAsync(string clientRequestId)
    {
        await using var connection = await _db.OpenAsync();
        return await connection.QueryFirstOrDefaultAsync<HistoryRow>(
            @"SELECT id, job_id, old_status, new_status, changed_by, assigned_to, reason, old_job_date, new_job_date,
                     change_note, arrival_distance_m, arrival_latitude, arrival_longitude, arrival_accuracy_m,
                     arrival_flagged, client_action_at, received_at, clock_flagged, CONCAT(client_request_id) AS client_request_id
              FROM job_status_history WHERE client_request_id = @Id",
            new { Id = clientRequestId });
    }

    public async Task<IReadOnlyList<HistoryEntryDto>> ListHistoryAsync(int jobId)
    {
        // Coordinates are deliberately not selected: the trail shows distance, accuracy and warning only.
        await using var connection = await _db.OpenAsync();
        var rows = await connection.QueryAsync<HistoryEntryDto>(
            @"SELECT h.id, h.job_id, h.old_status, h.new_status, h.changed_by, cb.name AS changed_by_name,
                     h.assigned_to, atu.name AS assigned_to_name, h.reason, h.old_job_date, h.new_job_date, h.change_note,
                     h.arrival_distance_m, h.arrival_accuracy_m, h.arrival_flagged,
                     h.client_action_at, h.received_at, h.clock_flagged
              FROM job_status_history h
              JOIN users cb ON cb.id = h.changed_by
              LEFT JOIN users atu ON atu.id = h.assigned_to
              WHERE h.job_id = @JobId
              ORDER BY h.id",
            new { JobId = jobId });
        return rows.ToList();
    }

    public async Task<IReadOnlyList<JobDto>> FindOverlapsAsync(
        int technicianId, DateOnly date, TimeOnly start, TimeOnly end, int excludeJobId)
    {
        await using var connection = await _db.OpenAsync();
        var rows = await connection.QueryAsync<JobDto>(
            Select + @" WHERE j.is_deleted = 0 AND j.assigned_to = @TechnicianId AND j.job_date = @Date
                          AND j.status IN ('assigned','started') AND j.id <> @ExcludeId
                          AND j.window_start < @End AND j.window_end > @Start
                        ORDER BY j.window_start, j.id",
            new { TechnicianId = technicianId, Date = date, Start = start, End = end, ExcludeId = excludeJobId });
        return rows.ToList();
    }
}
