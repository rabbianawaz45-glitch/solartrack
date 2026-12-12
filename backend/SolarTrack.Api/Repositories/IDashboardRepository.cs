using SolarTrack.Api.Models;

namespace SolarTrack.Api.Repositories;

public interface IDashboardRepository
{
    Task<DashboardDto> GetAsync(TimeContext time);
}
