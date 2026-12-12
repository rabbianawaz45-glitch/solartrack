using Microsoft.Extensions.Options;
using SolarTrack.Api.Infrastructure;
using SolarTrack.Api.Models;
using SolarTrack.Api.Repositories;

namespace SolarTrack.Api.Services;

public interface IJobService
{
    Task<IReadOnlyList<JobDto>> ListAsync(JobQuery query);
    Task<IReadOnlyList<JobDto>> ListMineAsync(Actor actor, DateOnly? date);
    Task<JobDto> GetAsync(Actor actor, int id);
    Task<JobSaveResponse> CreateAsync(Actor actor, CreateJobRequest request);
    Task<JobSaveResponse> UpdateAsync(Actor actor, int id, UpdateJobRequest request);
    Task DeleteAsync(Actor actor, int id, int version);
    Task<JobSaveResponse> AssignAsync(Actor actor, int id, AssignJobRequest request);
    Task<IReadOnlyList<HistoryEntryDto>> GetHistoryAsync(int id);
    Task<JobSaveResponse> FollowUpAsync(Actor actor, int id, FollowUpRequest request);
    Task<JobDto> StartAsync(Actor actor, int id, StartJobRequest request);
    Task<JobDto> CompleteAsync(Actor actor, int id, CompleteJobRequest request);
    Task<JobDto> FailAsync(Actor actor, int id, FailJobRequest request);
}

/// <summary>
/// The job rules: create, edit, assign, delete (soft), the status flow, the version check, the duty check,
/// the arrival check and the clock rules. Every change to a job and its history row happen in one transaction.
/// </summary>
public class JobService : IJobService
{
    private const string VersionMessage = "This job was changed by another planner. Reload to see the latest version";

    private readonly IJobRepository _jobs;
    private readonly IUserRepository _users;
    private readonly ISiteRepository _sites;
    private readonly IJobTypeRepository _types;
    private readonly IDutyRepository _duty;
    private readonly IReportRepository _reports;
    private readonly IClock _clock;
    private readonly AppOptions _options;

    public JobService(IJobRepository jobs, IUserRepository users, ISiteRepository sites, IJobTypeRepository types,
        IDutyRepository duty, IReportRepository reports, IClock clock, IOptions<AppOptions> options)
    {
        _jobs = jobs;
        _users = users;
        _sites = sites;
        _types = types;
        _duty = duty;
        _reports = reports;
        _clock = clock;
        _options = options.Value;
    }

    // ------------------------------------------------------------------ queries

    public async Task<IReadOnlyList<JobDto>> ListAsync(JobQuery query)
    {
        if (!string.IsNullOrWhiteSpace(query.Filter) && !JobFilters.IsKnown(query.Filter))
            throw ApiException.Field("filter", "The filter must be overdue, atrisk, unassigned, inprogress or completedtoday.");
        if (query.From != null && query.To != null && query.To < query.From)
            throw ApiException.Field("to", "The end date must not be before the start date.");
        var rows = await _jobs.QueryAsync(query, TimeContextFactory.Build(_clock));
        foreach (var row in rows) Enrich(row);
        return rows;
    }

    public async Task<IReadOnlyList<JobDto>> ListMineAsync(Actor actor, DateOnly? date)
    {
        var day = date ?? _clock.LocalToday;
        // On today's list a job the technician started on an earlier day and never finished stays visible,
        // otherwise it could not be completed or failed from the phone.
        var rows = await _jobs.ListForTechnicianAsync(actor.UserId, day, day == _clock.LocalToday);
        foreach (var row in rows) Enrich(row);
        return rows;
    }

    public async Task<JobDto> GetAsync(Actor actor, int id)
    {
        var job = await RequireAsync(id);
        if (actor.IsFieldStaff && job.AssignedTo != actor.UserId)
            throw new ApiException(403, "FORBIDDEN", "This job is not assigned to you.");
        return Enrich(job);
    }

    public async Task<IReadOnlyList<HistoryEntryDto>> GetHistoryAsync(int id)
    {
        await RequireAsync(id);
        return await _jobs.ListHistoryAsync(id);
    }

    // ------------------------------------------------------------------ create, edit, assign, delete

    public async Task<JobSaveResponse> CreateAsync(Actor actor, CreateJobRequest request)
    {
        JobStatusFlow.Check(null, JobStatus.Created, actor, false).ThrowIfDenied();

        var site = await _sites.GetAsync(request.SiteId)
                   ?? throw ApiException.Field("siteId", "The selected site does not exist.");
        await RequireActiveTypeAsync(request.JobTypeId);
        EnsureNotInPast(request.JobDate, "jobDate");

        UserRecord? technician = null;
        if (request.AssignedTo != null) technician = await RequireTechnicianAsync(request.AssignedTo.Value, "assignedTo");

        // Create (and Assign) are written together, each with its own history row.
        var now = _clock.UtcNow;
        var job = new NewJob
        {
            Title = request.Title.Trim(),
            Description = (request.Description ?? "").Trim(),
            SiteId = site.Id,
            JobTypeId = request.JobTypeId,
            JobDate = request.JobDate,
            WindowStart = request.WindowStart,
            WindowEnd = request.WindowEnd,
            Priority = NormalPriority(request.Priority),
            AssignedTo = technician?.Id,
            Status = technician == null ? JobStatus.Created : JobStatus.Assigned,
            CreatedBy = actor.UserId
        };
        job.History.Add(OfficeRow(actor, null, JobStatus.Created, null, now));
        if (technician != null)
            job.History.Add(OfficeRow(actor, JobStatus.Created, JobStatus.Assigned, technician.Id, now));

        var id = await _jobs.InsertAsync(job);
        return await SavedAsync(id, warnForTechnician: technician != null);
    }

    public async Task<JobSaveResponse> UpdateAsync(Actor actor, int id, UpdateJobRequest request)
    {
        var job = await RequireAsync(id);
        JobStatusFlow.CheckEditable(job.Status, "edited").ThrowIfDenied();
        if (job.Version != request.Version) throw await ConflictAsync(id);

        if (request.JobTypeId != job.JobTypeId) await RequireActiveTypeAsync(request.JobTypeId);

        var dateChanged = request.JobDate != job.JobDate;
        var windowChanged = request.WindowStart != job.WindowStart || request.WindowEnd != job.WindowEnd;
        if (dateChanged) EnsureNotInPast(request.JobDate, "jobDate");

        var change = ChangeFrom(job);
        change.Title = request.Title.Trim();
        change.Description = (request.Description ?? "").Trim();
        change.JobTypeId = request.JobTypeId;
        change.JobDate = request.JobDate;
        change.WindowStart = request.WindowStart;
        change.WindowEnd = request.WindowEnd;
        change.Priority = NormalPriority(request.Priority);

        // Every change to the date or time window leaves a trace in the status trail.
        if (dateChanged || windowChanged)
        {
            var row = OfficeRow(actor, job.Status, job.Status, job.AssignedTo, _clock.UtcNow);
            if (dateChanged) { row.OldJobDate = job.JobDate; row.NewJobDate = request.JobDate; }
            if (windowChanged)
                row.ChangeNote = $"Time window changed from {Format(job.WindowStart)}-{Format(job.WindowEnd)} " +
                                 $"to {Format(request.WindowStart)}-{Format(request.WindowEnd)}";
            change.History.Add(row);
        }

        await ApplyOrConflictAsync(change);
        return await SavedAsync(id, warnForTechnician: job.AssignedTo != null);
    }

    public async Task DeleteAsync(Actor actor, int id, int version)
    {
        var job = await RequireAsync(id);
        JobStatusFlow.CheckEditable(job.Status, "deleted").ThrowIfDenied();
        if (job.Version != version) throw await ConflictAsync(id);

        // The job is only flagged as removed; it and its history rows stay in the database (section 4.1).
        var now = _clock.UtcNow;
        var change = ChangeFrom(job);
        change.IsDeleted = true;
        change.DeletedBy = actor.UserId;
        change.DeletedAt = now;
        var row = OfficeRow(actor, job.Status, job.Status, job.AssignedTo, now);
        row.ChangeNote = "Job removed before it was started";
        change.History.Add(row);

        await ApplyOrConflictAsync(change);
    }

    public async Task<JobSaveResponse> AssignAsync(Actor actor, int id, AssignJobRequest request)
    {
        var job = await RequireAsync(id);
        JobStatusFlow.Check(job.Status, JobStatus.Assigned, actor, false).ThrowIfDenied();
        if (job.Version != request.Version) throw await ConflictAsync(id);

        var technician = await RequireTechnicianAsync(request.TechnicianId, "technicianId");
        var newDate = request.JobDate ?? job.JobDate;
        var dateChanged = newDate != job.JobDate;
        if (dateChanged) EnsureNotInPast(newDate, "jobDate");

        if (job.Status == JobStatus.Assigned && job.AssignedTo == technician.Id && !dateChanged)
            throw ApiException.Field("technicianId", "This job is already assigned to this technician on this date.");

        var change = ChangeFrom(job);
        change.Status = JobStatus.Assigned;
        change.AssignedTo = technician.Id;
        change.JobDate = newDate;

        // The history row carries the new technician and, for a reschedule, the old and new date.
        var row = OfficeRow(actor, job.Status, JobStatus.Assigned, technician.Id, _clock.UtcNow);
        if (dateChanged) { row.OldJobDate = job.JobDate; row.NewJobDate = newDate; }
        change.History.Add(row);

        await ApplyOrConflictAsync(change);
        return await SavedAsync(id, warnForTechnician: true);
    }

    public async Task<JobSaveResponse> FollowUpAsync(Actor actor, int id, FollowUpRequest request)
    {
        var failed = await RequireAsync(id);
        if (failed.Status != JobStatus.Failed)
            throw new ApiException(409, "INVALID_TRANSITION", "A follow-up job can only be created from a failed job.");

        var date = request.JobDate ?? _clock.LocalToday;
        EnsureNotInPast(date, "jobDate");
        var start = request.WindowStart ?? failed.WindowStart;
        var end = request.WindowEnd ?? failed.WindowEnd;
        if (end <= start) throw ApiException.Field("windowEnd", "The window must end after it starts.");

        var title = string.IsNullOrWhiteSpace(request.Title) ? "Follow-up: " + failed.Title : request.Title.Trim();
        if (title.Length > 150) title = title[..150];

        // Copies the site and type and links to the failed job; the planner assigns it like any other.
        var job = new NewJob
        {
            Title = title,
            Description = failed.Description,
            SiteId = failed.SiteId,
            JobTypeId = failed.JobTypeId,
            JobDate = date,
            WindowStart = start,
            WindowEnd = end,
            Priority = failed.Priority,
            Status = JobStatus.Created,
            CreatedBy = actor.UserId,
            FollowUpOf = failed.Id
        };
        var row = OfficeRow(actor, null, JobStatus.Created, null, _clock.UtcNow);
        row.ChangeNote = $"Follow-up of job {failed.Id}";
        job.History.Add(row);

        var newId = await _jobs.InsertAsync(job);
        return await SavedAsync(newId, warnForTechnician: false);
    }

    // ------------------------------------------------------------------ technician actions

    public Task<JobDto> StartAsync(Actor actor, int id, StartJobRequest request) =>
        ChangeStatusAsync(actor, id, request.ClientRequestId, JobStatus.Started, async (job, received) =>
        {
            var (effective, flagged) = ClockRules.ResolveAction(
                request.ClientActionAt, received, job.JobDate, _clock.Offset, _options.ClockDriftMinutes);

            // Only on the job's date (the local date of the phone's action time).
            var actionDate = DateOnly.FromDateTime(_clock.ToLocal(effective));
            if (actionDate != job.JobDate)
                throw new ApiException(409, "NOT_JOB_DATE",
                    $"This job is dated {job.JobDate:dd MMM yyyy}. A job can only be started on its date.");

            // Needs a duty session that was open when the technician tapped Start (this also covers a queued Start).
            var session = await _duty.GetCoveringAsync(actor.UserId, effective,
                TimeSpan.FromMinutes(_options.ClockDriftMinutes));
            if (session == null)
                throw new ApiException(409, "DUTY_REQUIRED", "Go on duty before starting a job.");

            var row = TechnicianRow(actor, job, JobStatus.Started, effective, received, flagged, request.ClientRequestId);

            // Arrival check (section 8.4): never blocks the start, only flags it for the planner.
            if (request.Latitude != null && request.Longitude != null)
            {
                var distance = GeoMath.DistanceMeters(request.Latitude.Value, request.Longitude.Value,
                    (double)job.SiteLatitude, (double)job.SiteLongitude);
                row.ArrivalDistanceM = Math.Round((decimal)distance, 1);
                row.ArrivalLatitude = Math.Round((decimal)request.Latitude.Value, 6);
                row.ArrivalLongitude = Math.Round((decimal)request.Longitude.Value, 6);
                row.ArrivalAccuracyM = request.AccuracyM == null ? null : Math.Round((decimal)request.AccuracyM.Value, 1);
                row.ArrivalFlagged = GeoMath.IsFarFromSite(distance, _options.ArrivalThresholdMeters, request.AccuracyM);
            }

            var change = ChangeFrom(job);
            change.Status = JobStatus.Started;
            change.StartedAt = effective;
            change.History.Add(row);
            return change;
        });

    public Task<JobDto> CompleteAsync(Actor actor, int id, CompleteJobRequest request) =>
        ChangeStatusAsync(actor, id, request.ClientRequestId, JobStatus.Completed, async (job, received) =>
        {
            // The completion report must already be submitted ("Submit report" queues the report, then Complete).
            var report = await _reports.GetByJobAsync(job.Id);
            if (report == null)
                throw new ApiException(409, "REPORT_REQUIRED", "Submit the completion report before completing this job.");
            if (report.Outcome != ReportOutcome.Completed)
                throw new ApiException(409, "FAILURE_REPORT_ONLY",
                    "This job has a failure report, so it can only be failed, not completed.");

            var (effective, flagged) = ClockRules.ResolveAction(
                request.ClientActionAt, received, job.JobDate, _clock.Offset, _options.ClockDriftMinutes);

            var change = ChangeFrom(job);
            change.Status = JobStatus.Completed;
            change.CompletedAt = effective;
            change.History.Add(TechnicianRow(actor, job, JobStatus.Completed, effective, received, flagged, request.ClientRequestId));
            return change;
        });

    public Task<JobDto> FailAsync(Actor actor, int id, FailJobRequest request) =>
        ChangeStatusAsync(actor, id, request.ClientRequestId, JobStatus.Failed, (job, received) =>
        {
            var reason = request.Reason.Trim();
            if (reason.Length == 0) throw ApiException.Field("reason", "Enter the reason the job failed.");

            // A planner or administrator failing a Started job on a technician's behalf has no phone time.
            var (effective, flagged) = actor.IsOffice
                ? (received, false)
                : ClockRules.ResolveAction(request.ClientActionAt, received, job.JobDate, _clock.Offset, _options.ClockDriftMinutes);

            var row = TechnicianRow(actor, job, JobStatus.Failed, effective, received, flagged, request.ClientRequestId);
            row.Reason = reason;

            var change = ChangeFrom(job);
            change.Status = JobStatus.Failed;
            change.History.Add(row);
            return Task.FromResult(change);
        });

    /// <summary>
    /// Shared path for start, complete and fail: replay check (a retried client request returns the earlier result),
    /// ownership, the status flow, then the action's own checks and one atomic update guarded by the version.
    /// If the job changed in between, it is read again and re-checked.
    /// </summary>
    private async Task<JobDto> ChangeStatusAsync(Actor actor, int id, string? clientRequestId, string target,
        Func<JobDto, DateTime, Task<JobChange>> build)
    {
        var requestId = NormalizeRequestId(clientRequestId);

        for (var attempt = 0; attempt < 3; attempt++)
        {
            var replay = await FindReplayAsync(actor, id, requestId);
            if (replay != null) return Enrich(replay);

            // A removed job is 404 (a queued action for it is rejected with 404).
            var job = await RequireAsync(id);

            var isOwner = job.AssignedTo == actor.UserId;
            if (actor.IsFieldStaff && !isOwner)
                throw new ApiException(403, "FORBIDDEN", "This job is not assigned to you.");

            JobStatusFlow.Check(job.Status, target, actor, isOwner).ThrowIfDenied();

            var change = await build(job, _clock.UtcNow);
            var result = await _jobs.ApplyChangeAsync(change);
            if (result == ChangeResult.Ok) return Enrich(await RequireAsync(id));
            // VersionConflict or DuplicateRequest: look again (the replay check at the top handles a duplicate).
        }

        throw new ApiException(409, "VERSION_CONFLICT", "The job changed while you were working on it. Try again.");
    }

    private async Task<JobDto?> FindReplayAsync(Actor actor, int jobId, string? requestId)
    {
        if (requestId == null) return null;
        var earlier = await _jobs.FindHistoryByRequestAsync(requestId);
        if (earlier == null) return null;

        if (earlier.JobId != jobId || earlier.ChangedBy != actor.UserId)
            throw new ApiException(409, "REQUEST_ID_REUSED", "This request id was already used for a different action.");

        return await _jobs.GetAsync(jobId);
    }

    // ------------------------------------------------------------------ helpers

    private async Task<JobDto> RequireAsync(int id) =>
        await _jobs.GetAsync(id) ?? throw new ApiException(404, "NOT_FOUND", "Job not found.");

    private JobDto Enrich(JobDto job)
    {
        var now = _clock.LocalNow;
        job.IsOverdue = JobRules.IsOverdue(job.Status, job.JobDate, job.WindowEnd, now);
        job.IsAtRisk = JobRules.IsAtRisk(job.Status, job.JobDate, job.WindowStart, now);
        return job;
    }

    private async Task<JobSaveResponse> SavedAsync(int id, bool warnForTechnician)
    {
        var job = Enrich(await RequireAsync(id));
        var response = new JobSaveResponse { Job = job };

        // Overlapping windows are allowed but the planner is warned (a Stretch item).
        if (warnForTechnician && job.AssignedTo != null)
        {
            var overlaps = await _jobs.FindOverlapsAsync(job.AssignedTo.Value, job.JobDate, job.WindowStart, job.WindowEnd, job.Id);
            foreach (var other in overlaps)
            {
                response.Warnings.Add(
                    $"{job.AssignedToName} already has \"{other.Title}\" ({Format(other.WindowStart)}-{Format(other.WindowEnd)}) " +
                    "in an overlapping time window.");
            }
        }
        return response;
    }

    private async Task ApplyOrConflictAsync(JobChange change)
    {
        var result = await _jobs.ApplyChangeAsync(change);
        if (result != ChangeResult.Ok) throw await ConflictAsync(change.Id);
    }

    /// <summary>409 with the current data of the job, so the planner can see what changed.</summary>
    private async Task<ApiException> ConflictAsync(int id)
    {
        var latest = await _jobs.GetAsync(id);
        return new ApiException(409, "VERSION_CONFLICT", VersionMessage, null, latest == null ? null : Enrich(latest));
    }

    private async Task RequireActiveTypeAsync(int jobTypeId)
    {
        var type = await _types.GetAsync(jobTypeId);
        if (type == null) throw ApiException.Field("jobTypeId", "The selected job type does not exist.");
        if (!type.IsActive) throw ApiException.Field("jobTypeId", "This job type is not available for new jobs.");
    }

    private async Task<UserRecord> RequireTechnicianAsync(int userId, string field)
    {
        var user = await _users.GetByIdAsync(userId);
        if (user == null || user.Role != Roles.FieldStaff)
            throw ApiException.Field(field, "Choose a technician from the list.");
        if (!user.IsActive)
            throw ApiException.Field(field, "This technician is deactivated.");
        return user;
    }

    private void EnsureNotInPast(DateOnly date, string field)
    {
        if (date < _clock.LocalToday) throw ApiException.Field(field, "The job date cannot be in the past.");
    }

    private static string NormalPriority(string? priority) =>
        string.IsNullOrWhiteSpace(priority) ? JobPriority.Normal : priority.Trim().ToLowerInvariant();

    private static string? NormalizeRequestId(string? id) =>
        Guid.TryParse(id, out var guid) ? guid.ToString("D") : null;

    private static string Format(TimeOnly time) => time.ToString("HH:mm");

    private static JobChange ChangeFrom(JobDto job) => new()
    {
        Id = job.Id,
        ExpectedVersion = job.Version,
        Title = job.Title,
        Description = job.Description,
        JobTypeId = job.JobTypeId,
        JobDate = job.JobDate,
        WindowStart = job.WindowStart,
        WindowEnd = job.WindowEnd,
        Priority = job.Priority,
        AssignedTo = job.AssignedTo,
        Status = job.Status,
        StartedAt = job.StartedAt,
        CompletedAt = job.CompletedAt
    };

    /// <summary>An office action has no phone time: client_action_at equals received_at.</summary>
    private static HistoryRow OfficeRow(Actor actor, string? oldStatus, string newStatus, int? assignedTo, DateTime now) => new()
    {
        OldStatus = oldStatus,
        NewStatus = newStatus,
        ChangedBy = actor.UserId,
        AssignedTo = assignedTo,
        ClientActionAt = now,
        ReceivedAt = now
    };

    private static HistoryRow TechnicianRow(Actor actor, JobDto job, string newStatus, DateTime effective,
        DateTime received, bool clockFlagged, string? clientRequestId) => new()
    {
        OldStatus = job.Status,
        NewStatus = newStatus,
        ChangedBy = actor.UserId,
        AssignedTo = job.AssignedTo,
        ClientActionAt = effective,
        ReceivedAt = received,
        ClockFlagged = clockFlagged,
        ClientRequestId = NormalizeRequestId(clientRequestId)
    };
}
