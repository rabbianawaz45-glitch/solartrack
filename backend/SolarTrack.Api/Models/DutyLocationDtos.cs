namespace SolarTrack.Api.Models;

public class DutySessionRecord
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? EndedAt { get; set; }
    public string? EndReason { get; set; }
}

/// <summary>Duty state for screen F2/F5.</summary>
public class DutyStateDto
{
    public bool IsOnDuty { get; set; }
    public int? SessionId { get; set; }
    public DateTime? StartedAt { get; set; }
    /// <summary>When the open session will close by itself (12 hours after it started).</summary>
    public DateTime? ExpiresAt { get; set; }
    /// <summary>Jobs dated today that are still Assigned or Started. When this reaches 0 the app asks whether to go off duty.</summary>
    public int OpenJobsToday { get; set; }
}

public class EndDutyRequest
{
    /// <summary>The phone's time when the technician tapped End duty (the end request may be queued offline).</summary>
    public DateTime? ClientActionAt { get; set; }
}

public class PingRequest
{
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double AccuracyM { get; set; }
    /// <summary>The phone's time of the reading (UTC).</summary>
    public DateTime? RecordedAt { get; set; }
}

public class StartedJobRefDto
{
    public int JobId { get; set; }
    public string Title { get; set; } = "";
    public string Site { get; set; } = "";
}

/// <summary>One on-duty technician for the live map (O8). Only the latest position, never history.</summary>
public class CurrentLocationDto
{
    public int UserId { get; set; }
    public string Name { get; set; } = "";
    public int SessionId { get; set; }
    public DateTime OnDutySince { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public double? AccuracyM { get; set; }
    /// <summary>When the server last received a ping from this technician.</summary>
    public DateTime? LastSeen { get; set; }
    public int? AgeSeconds { get; set; }
    /// <summary>True when the position is older than 2 minutes (drawn grey with its age).</summary>
    public bool IsStale { get; set; }
    public StartedJobRefDto? Job { get; set; }
}

/// <summary>Row returned by the live-map query.</summary>
public class CurrentLocationRow
{
    public int UserId { get; set; }
    public string Name { get; set; } = "";
    public int SessionId { get; set; }
    public DateTime SessionStartedAt { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public decimal? AccuracyM { get; set; }
    public DateTime? ReceivedAt { get; set; }
    public int? JobId { get; set; }
    public string? JobTitle { get; set; }
    public string? JobSite { get; set; }
}

public class PingRecord
{
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public decimal AccuracyM { get; set; }
    public DateTime RecordedAt { get; set; }
    public DateTime ReceivedAt { get; set; }
}

/// <summary>A position kept as proof of a visit (at a Start or a report submission). Shown only to the technician it belongs to.</summary>
public class StoredPositionDto
{
    /// <summary>"start" or "report"</summary>
    public string Kind { get; set; } = "";
    public int JobId { get; set; }
    public string JobTitle { get; set; } = "";
    public DateTime OccurredAt { get; set; }
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
}

/// <summary>Screen F5: the location data held about the signed-in technician and what the office can see.</summary>
public class MyDataDto
{
    public PingRecord? LatestPing { get; set; }
    public List<StoredPositionDto> StoredPositions { get; set; } = new();
    public string OfficeSees { get; set; } = "";
    public string KeptFor { get; set; } = "";
}
