using Dapper;
using SolarTrack.Api.Infrastructure;
using SolarTrack.Api.Models;

namespace SolarTrack.Api.Repositories;

/// <summary>All dashboard figures are SQL aggregates on indexed columns; nothing is counted in Angular.</summary>
public class DashboardRepository : IDashboardRepository
{
    private readonly IDbConnectionFactory _db;

    public DashboardRepository(IDbConnectionFactory db) { _db = db; }

    public async Task<DashboardDto> GetAsync(TimeContext time)
    {
        var parameters = new
        {
            time.Today, time.NowLocal, time.AtRiskCutoff, time.DayStartUtc, time.DayEndUtc
        };

        await using var connection = await _db.OpenAsync();

        // One pass over the live jobs; each card uses the same condition as its filtered list (JobFilters).
        var counts = await connection.QuerySingleAsync<CountRow>(
            $@"SELECT
                 COALESCE(SUM(CASE WHEN {JobFilters.CompletedToday} THEN 1 ELSE 0 END), 0) AS completed_today,
                 COALESCE(SUM(CASE WHEN {JobFilters.InProgress}     THEN 1 ELSE 0 END), 0) AS in_progress,
                 COALESCE(SUM(CASE WHEN {JobFilters.Overdue}        THEN 1 ELSE 0 END), 0) AS overdue,
                 COALESCE(SUM(CASE WHEN {JobFilters.Unassigned}     THEN 1 ELSE 0 END), 0) AS unassigned,
                 COALESCE(SUM(CASE WHEN {JobFilters.AtRisk}         THEN 1 ELSE 0 END), 0) AS at_risk
               FROM jobs j WHERE j.is_deleted = 0",
            parameters);

        var atRisk = (await connection.QueryAsync<AtRiskJobDto>(
            $@"SELECT j.id AS job_id, j.title, c.name AS site_name, u.name AS technician_name,
                      j.job_date, j.window_start, j.window_end, j.status,
                      TIMESTAMPDIFF(MINUTE, TIMESTAMP(j.job_date, j.window_start), @NowLocal) AS late_by_minutes
               FROM jobs j
               JOIN sites s ON s.id = j.site_id
               JOIN customers c ON c.id = s.customer_id
               JOIN users u ON u.id = j.assigned_to
               WHERE j.is_deleted = 0 AND {JobFilters.AtRisk}
               ORDER BY j.window_start, j.id",
            parameters)).ToList();

        return new DashboardDto
        {
            Today = time.Today,
            CompletedToday = (int)counts.CompletedToday,
            InProgress = (int)counts.InProgress,
            Overdue = (int)counts.Overdue,
            Unassigned = (int)counts.Unassigned,
            AtRiskCount = (int)counts.AtRisk,
            AtRisk = atRisk
        };
    }

    private class CountRow
    {
        public long CompletedToday { get; set; }
        public long InProgress { get; set; }
        public long Overdue { get; set; }
        public long Unassigned { get; set; }
        public long AtRisk { get; set; }
    }
}
