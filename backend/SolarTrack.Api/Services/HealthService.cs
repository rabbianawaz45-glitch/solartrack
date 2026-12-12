using SolarTrack.Api.Infrastructure;
using SolarTrack.Api.Models;
using SolarTrack.Api.Repositories;

namespace SolarTrack.Api.Services;

public interface IHealthService
{
    Task<HealthResponse> CheckAsync();
}

public class HealthService : IHealthService
{
    private readonly IHealthRepository _health;

    public HealthService(IHealthRepository health)
    {
        _health = health;
    }

    public async Task<HealthResponse> CheckAsync()
    {
        if (!await _health.CanConnectAsync())
        {
            throw new ApiException(503, "DATABASE_UNAVAILABLE", "The API cannot reach the database.");
        }

        return new HealthResponse();
    }
}
