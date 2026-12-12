namespace SolarTrack.Api.Services;

/// <summary>Job statuses exactly as stored in jobs.status.</summary>
public static class JobStatus
{
    public const string Created = "created";
    public const string Assigned = "assigned";
    public const string Started = "started";
    public const string Completed = "completed";
    public const string Failed = "failed";

    public static readonly string[] All = { Created, Assigned, Started, Completed, Failed };

    public static bool IsFinal(string status) => status == Completed || status == Failed;
    public static bool IsEditable(string status) => status == Created || status == Assigned;
}

public static class JobPriority
{
    public const string Low = "low";
    public const string Normal = "normal";
    public const string High = "high";
    public static readonly string[] All = { Low, Normal, High };
}

public static class ReportOutcome
{
    public const string Completed = "completed";
    public const string Failed = "failed";
}
