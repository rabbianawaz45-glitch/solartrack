namespace SolarTrack.Api.Models;

/// <summary>One job with its site, customer, type and technician. Used for lists and for detail.</summary>
public class JobDto
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public int SiteId { get; set; }
    public string SiteAddress { get; set; } = "";
    public decimal SiteLatitude { get; set; }
    public decimal SiteLongitude { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = "";
    public string CustomerPhone { get; set; } = "";
    public int JobTypeId { get; set; }
    public string JobTypeName { get; set; } = "";
    public DateOnly JobDate { get; set; }
    public TimeOnly WindowStart { get; set; }
    public TimeOnly WindowEnd { get; set; }
    public string Priority { get; set; } = "normal";
    public int? AssignedTo { get; set; }
    public string? AssignedToName { get; set; }
    public string Status { get; set; } = "created";
    /// <summary>Send this back on PUT, assign and DELETE (section 8.3).</summary>
    public int Version { get; set; }
    public int CreatedBy { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public int? FollowUpOf { get; set; }
    /// <summary>"completed" or "failed" once a report was submitted, else null.</summary>
    public string? ReportOutcome { get; set; }
    public bool IsOverdue { get; set; }
    public bool IsAtRisk { get; set; }
}

/// <summary>Create, update and assign answer with the job and any non-blocking warnings (overlapping windows).</summary>
public class JobSaveResponse
{
    public JobDto Job { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}

public class CreateJobRequest
{
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public int SiteId { get; set; }
    public int JobTypeId { get; set; }
    public DateOnly JobDate { get; set; }
    public TimeOnly WindowStart { get; set; }
    public TimeOnly WindowEnd { get; set; }
    /// <summary>low, normal or high</summary>
    public string Priority { get; set; } = "normal";
    /// <summary>Leave empty to save the job as Created; a technician id creates and assigns in one save.</summary>
    public int? AssignedTo { get; set; }
}

/// <summary>The site is fixed when the job is created, so it is not part of an update.</summary>
public class UpdateJobRequest
{
    public int Version { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public int JobTypeId { get; set; }
    public DateOnly JobDate { get; set; }
    public TimeOnly WindowStart { get; set; }
    public TimeOnly WindowEnd { get; set; }
    public string Priority { get; set; } = "normal";
}

public class AssignJobRequest
{
    public int Version { get; set; }
    public int TechnicianId { get; set; }
    /// <summary>Optional new date (reschedule). A different date is recorded as a date change.</summary>
    public DateOnly? JobDate { get; set; }
}

public class FollowUpRequest
{
    /// <summary>Defaults to today.</summary>
    public DateOnly? JobDate { get; set; }
    /// <summary>Default to the failed job's window.</summary>
    public TimeOnly? WindowStart { get; set; }
    public TimeOnly? WindowEnd { get; set; }
    public string? Title { get; set; }
}

public class StartJobRequest
{
    /// <summary>Generated on the phone so a retry cannot start the job twice.</summary>
    public string? ClientRequestId { get; set; }
    /// <summary>The phone's time of the tap (UTC).</summary>
    public DateTime? ClientActionAt { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public double? AccuracyM { get; set; }
}

public class CompleteJobRequest
{
    public string? ClientRequestId { get; set; }
    public DateTime? ClientActionAt { get; set; }
}

public class FailJobRequest
{
    public string? ClientRequestId { get; set; }
    public DateTime? ClientActionAt { get; set; }
    public string Reason { get; set; } = "";
}

/// <summary>Filters for the planner's job list (GET /api/jobs).</summary>
public class JobQuery
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    /// <summary>Comma separated statuses, for example "assigned,started".</summary>
    public string? Status { get; set; }
    /// <summary>overdue, atrisk, unassigned, inprogress or completedtoday (what the dashboard cards link to).</summary>
    public string? Filter { get; set; }
    public int? TechnicianId { get; set; }
}

/// <summary>
/// One row of the status trail. Shows the arrival distance, accuracy and warning, never coordinates (O9).
/// </summary>
public class HistoryEntryDto
{
    public int Id { get; set; }
    public int JobId { get; set; }
    public string? OldStatus { get; set; }
    public string NewStatus { get; set; } = "";
    public int ChangedBy { get; set; }
    public string ChangedByName { get; set; } = "";
    public int? AssignedTo { get; set; }
    public string? AssignedToName { get; set; }
    public string? Reason { get; set; }
    public DateOnly? OldJobDate { get; set; }
    public DateOnly? NewJobDate { get; set; }
    public string? ChangeNote { get; set; }
    public decimal? ArrivalDistanceM { get; set; }
    public decimal? ArrivalAccuracyM { get; set; }
    public bool ArrivalFlagged { get; set; }
    public DateTime ClientActionAt { get; set; }
    public DateTime ReceivedAt { get; set; }
    public bool ClockFlagged { get; set; }
}

/// <summary>A row of job_status_history as the repository writes and reads it (includes coordinates; internal use).</summary>
public class HistoryRow
{
    public int Id { get; set; }
    public int JobId { get; set; }
    public string? OldStatus { get; set; }
    public string NewStatus { get; set; } = "";
    public int ChangedBy { get; set; }
    public int? AssignedTo { get; set; }
    public string? Reason { get; set; }
    public DateOnly? OldJobDate { get; set; }
    public DateOnly? NewJobDate { get; set; }
    public string? ChangeNote { get; set; }
    public decimal? ArrivalDistanceM { get; set; }
    public decimal? ArrivalLatitude { get; set; }
    public decimal? ArrivalLongitude { get; set; }
    public decimal? ArrivalAccuracyM { get; set; }
    public bool ArrivalFlagged { get; set; }
    public DateTime ClientActionAt { get; set; }
    public DateTime ReceivedAt { get; set; }
    public bool ClockFlagged { get; set; }
    public string? ClientRequestId { get; set; }
}

/// <summary>Everything that changes on a job in one atomic step, plus the history rows written with it.</summary>
public class JobChange
{
    public int Id { get; set; }
    public int ExpectedVersion { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public int JobTypeId { get; set; }
    public DateOnly JobDate { get; set; }
    public TimeOnly WindowStart { get; set; }
    public TimeOnly WindowEnd { get; set; }
    public string Priority { get; set; } = "normal";
    public int? AssignedTo { get; set; }
    public string Status { get; set; } = "";
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public bool IsDeleted { get; set; }
    public int? DeletedBy { get; set; }
    public DateTime? DeletedAt { get; set; }
    public List<HistoryRow> History { get; set; } = new();
}

public class NewJob
{
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public int SiteId { get; set; }
    public int JobTypeId { get; set; }
    public DateOnly JobDate { get; set; }
    public TimeOnly WindowStart { get; set; }
    public TimeOnly WindowEnd { get; set; }
    public string Priority { get; set; } = "normal";
    public int? AssignedTo { get; set; }
    public string Status { get; set; } = "created";
    public int CreatedBy { get; set; }
    public int? FollowUpOf { get; set; }
    public List<HistoryRow> History { get; set; } = new();
}

public enum ChangeResult
{
    Ok,
    VersionConflict,
    DuplicateRequest
}

/// <summary>The clock values SQL needs, worked out once per request from the local (Lahore) time.</summary>
public class TimeContext
{
    public DateOnly Today { get; set; }
    public DateTime NowLocal { get; set; }
    public DateTime AtRiskCutoff { get; set; }
    public DateTime DayStartUtc { get; set; }
    public DateTime DayEndUtc { get; set; }
}
