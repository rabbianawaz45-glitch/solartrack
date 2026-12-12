using Microsoft.Extensions.Options;
using SolarTrack.Api.Infrastructure;
using SolarTrack.Api.Repositories;

namespace SolarTrack.Api.Services;

/// <summary>
/// Scheduled jobs (section 8.1). Every few minutes: close duty sessions older than 12 hours (end_reason timeout).
/// About once an hour: delete pings older than 30 days, delete duty sessions older than 12 months, and anonymise
/// users who were deactivated more than 12 months ago. All periods are configuration settings (section "App").
/// </summary>
public class MaintenanceService : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly IClock _clock;
    private readonly AppOptions _options;
    private readonly ILogger<MaintenanceService> _logger;
    private DateTime _lastCleanupUtc = DateTime.MinValue;

    public MaintenanceService(IServiceScopeFactory scopes, IClock clock, IOptions<AppOptions> options,
        ILogger<MaintenanceService> logger)
    {
        _scopes = scopes;
        _clock = clock;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.MaintenanceEnabled) return;

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(Math.Max(1, _options.MaintenanceIntervalMinutes)));
        do
        {
            try
            {
                await RunOnceAsync();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Scheduled maintenance failed; it will try again at the next run.");
            }
        }
        while (await WaitAsync(timer, stoppingToken));
    }

    private static async Task<bool> WaitAsync(PeriodicTimer timer, CancellationToken token)
    {
        try { return await timer.WaitForNextTickAsync(token); }
        catch (OperationCanceledException) { return false; }
    }

    /// <summary>One pass. Public so it can be run from a test or a console command.</summary>
    public async Task RunOnceAsync()
    {
        using var scope = _scopes.CreateScope();
        var duty = scope.ServiceProvider.GetRequiredService<IDutyRepository>();
        var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        var now = _clock.UtcNow;

        var closed = await duty.CloseExpiredSessionsAsync(now, _options.DutySessionMaxHours);
        if (closed > 0) _logger.LogInformation("Closed {Count} duty session(s) older than {Hours} hours.", closed, _options.DutySessionMaxHours);

        if (now - _lastCleanupUtc < TimeSpan.FromHours(1)) return;
        _lastCleanupUtc = now;

        var pings = await duty.DeletePingsOlderThanAsync(now.AddDays(-_options.PingRetentionDays));
        var sessions = await duty.DeleteSessionsOlderThanAsync(now.AddMonths(-_options.DutySessionRetentionMonths));
        var former = await users.AnonymiseFormerUsersAsync(now.AddMonths(-_options.FormerUserMonths));
        _logger.LogInformation("Cleanup: {Pings} ping(s), {Sessions} duty session(s) deleted; {Users} user(s) anonymised.",
            pings, sessions, former);
    }
}
