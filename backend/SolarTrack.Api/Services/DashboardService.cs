using SolarTrack.Api.Infrastructure;
using SolarTrack.Api.Models;
using SolarTrack.Api.Repositories;

namespace SolarTrack.Api.Services;

public interface IDashboardService
{
    Task<DashboardDto> GetAsync();
}

public class DashboardService : IDashboardService
{
    private readonly IDashboardRepository _dashboard;
    private readonly IClock _clock;

    public DashboardService(IDashboardRepository dashboard, IClock clock)
    {
        _dashboard = dashboard;
        _clock = clock;
    }

    public async Task<DashboardDto> GetAsync()
    {
        var dto = await _dashboard.GetAsync(TimeContextFactory.Build(_clock));
        dto.GeneratedAt = _clock.UtcNow;
        return dto;
    }
}
