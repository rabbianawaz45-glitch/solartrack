namespace SolarTrack.Api.Models;

public class AtRiskJobDto
{
    public int JobId { get; set; }
    public string Title { get; set; } = "";
    public string SiteName { get; set; } = "";
    public string TechnicianName { get; set; } = "";
    public DateOnly JobDate { get; set; }
    public TimeOnly WindowStart { get; set; }
    public TimeOnly WindowEnd { get; set; }
    public string Status { get; set; } = "";
    public int LateByMinutes { get; set; }
}

/// <summary>
/// All figures are counted in SQL. A job can appear in more than one card (for example At risk and
/// Overdue), so the cards are not meant to be added together.
/// </summary>
public class DashboardDto
{
    public DateTime GeneratedAt { get; set; }
    public DateOnly Today { get; set; }
    public int CompletedToday { get; set; }
    public int InProgress { get; set; }
    public int Overdue { get; set; }
    public int Unassigned { get; set; }
    public int AtRiskCount { get; set; }
    public List<AtRiskJobDto> AtRisk { get; set; } = new();
}
