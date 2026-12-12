namespace SolarTrack.Api.Services;

/// <summary>
/// Dashboard definitions from section 5 as pure functions. The same rules are written as SQL in
/// JobFilters (repositories) so the dashboard cards and the filtered lists they open always agree.
/// </summary>
public static class JobRules
{
    /// <summary>Not Completed or Failed, and the time window has ended.</summary>
    public static bool IsOverdue(string status, DateOnly jobDate, TimeOnly windowEnd, DateTime localNow)
    {
        if (JobStatus.IsFinal(status)) return false;
        return jobDate.ToDateTime(windowEnd) < localNow;
    }

    /// <summary>Assigned, dated today, window began more than 15 minutes ago, technician has not started.</summary>
    public static bool IsAtRisk(string status, DateOnly jobDate, TimeOnly windowStart, DateTime localNow)
    {
        if (status != JobStatus.Assigned) return false;
        if (jobDate != DateOnly.FromDateTime(localNow)) return false;
        return jobDate.ToDateTime(windowStart) < localNow.AddMinutes(-15);
    }
}
