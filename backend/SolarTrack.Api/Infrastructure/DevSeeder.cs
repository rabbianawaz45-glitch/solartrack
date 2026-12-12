using SolarTrack.Api.Repositories;
using SolarTrack.Api.Services;

namespace SolarTrack.Api.Infrastructure;

/// <summary>
/// Development only. seed.sql creates demo users with password_hash = '!pending'.
/// On start-up this gives each of them a real Argon2id hash of the demo password
/// (Seed:DemoPassword, default Solar@2026).
/// </summary>
public class DevSeeder
{
    private readonly IUserRepository _users;
    private readonly IPasswordService _passwords;
    private readonly IConfiguration _configuration;
    private readonly ILogger<DevSeeder> _logger;

    public DevSeeder(IUserRepository users, IPasswordService passwords,
        IConfiguration configuration, ILogger<DevSeeder> logger)
    {
        _users = users;
        _passwords = passwords;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task RunAsync()
    {
        var pending = await _users.ListWithPendingPasswordAsync();
        if (pending.Count == 0) return;

        var demoPassword = _configuration["Seed:DemoPassword"] ?? "Solar@2026";
        foreach (var user in pending)
        {
            await _users.SetPasswordHashAsync(user.Id, _passwords.Hash(demoPassword));
        }

        _logger.LogInformation("Set the demo password for {Count} demo users.", pending.Count);
    }
}
