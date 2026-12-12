using Dapper;
using SolarTrack.Api.Infrastructure;

namespace SolarTrack.Api.Repositories;

public interface IHealthRepository
{
    Task<bool> CanConnectAsync();
}

public class HealthRepository : IHealthRepository
{
    private readonly IDbConnectionFactory _db;

    public HealthRepository(IDbConnectionFactory db)
    {
        _db = db;
    }

    public async Task<bool> CanConnectAsync()
    {
        try
        {
            await using var connection = await _db.OpenAsync();
            var one = await connection.ExecuteScalarAsync<int>("SELECT 1");
            return one == 1;
        }
       catch (Exception ex)
{
    Console.WriteLine("DB ERROR: " + ex.Message);
    return false;
}
    }
}
