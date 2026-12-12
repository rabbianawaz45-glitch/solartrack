namespace SolarTrack.Api.Repositories;

/// <summary>
/// The dashboard definitions of section 5 as SQL conditions (no user input is ever put into these strings;
/// values arrive as parameters). The dashboard cards and the filtered lists they open use the same text,
/// so the two always agree. Removed jobs are excluded by the callers (j.is_deleted = 0).
/// Parameters: @Today, @NowLocal, @AtRiskCutoff, @DayStartUtc, @DayEndUtc (see TimeContext).
/// </summary>
public static class JobFilters
{
    public const string Unassigned = "j.status = 'created'";
    public const string InProgress = "j.status = 'started'";
    public const string CompletedToday =
        "j.status = 'completed' AND j.completed_at >= @DayStartUtc AND j.completed_at < @DayEndUtc";
    public const string Overdue =
        "j.status NOT IN ('completed','failed') AND j.job_date <= @Today AND TIMESTAMP(j.job_date, j.window_end) < @NowLocal";
    public const string AtRisk =
        "j.status = 'assigned' AND j.job_date = @Today AND TIMESTAMP(j.job_date, j.window_start) < @AtRiskCutoff";

    /// <summary>The condition for a filter name, or null when the name is not one of the five.</summary>
    public static string? For(string? filter) => filter?.Trim().ToLowerInvariant() switch
    {
        "unassigned" => Unassigned,
        "inprogress" => InProgress,
        "completedtoday" => CompletedToday,
        "overdue" => Overdue,
        "atrisk" => AtRisk,
        _ => null
    };

    public static bool IsKnown(string? filter) => For(filter) != null;
}
