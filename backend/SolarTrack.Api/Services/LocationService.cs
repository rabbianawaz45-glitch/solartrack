using Microsoft.Extensions.Options;
using SolarTrack.Api.Infrastructure;
using SolarTrack.Api.Models;
using SolarTrack.Api.Repositories;

namespace SolarTrack.Api.Services;

public interface ILocationService
{
    Task RecordAsync(Actor actor, PingRequest request);
    Task<IReadOnlyList<CurrentLocationDto>> CurrentAsync(Actor viewer);
}

public class LocationService : ILocationService
{
    private const int StaleAfterSeconds = 120;

    private readonly IDutyRepository _duty;
    private readonly IClock _clock;
    private readonly AppOptions _options;
    private readonly ILogger<LocationService> _logger;

    public LocationService(IDutyRepository duty, IClock clock, IOptions<AppOptions> options, ILogger<LocationService> logger)
    {
        _duty = duty;
        _clock = clock;
        _options = options.Value;
        _logger = logger;
    }

    public async Task RecordAsync(Actor actor, PingRequest request)
    {
        // Enforced here, not only in the app: a ping needs an open duty session of the same user.
        var session = await _duty.GetOpenAsync(actor.UserId);
        if (session == null)
            throw new ApiException(403, "NO_DUTY_SESSION", "You are not on duty, so your location is not recorded.");

        var received = _clock.UtcNow;
        if (session.StartedAt < received.AddHours(-_options.DutySessionMaxHours))
            throw new ApiException(403, "DUTY_SESSION_EXPIRED", "Your duty session has expired. Go on duty again.");

        // Pings are live: a phone time that is not within a few minutes of server time is replaced and flagged.
        var (recordedAt, flagged) = ClockRules.ResolvePing(request.RecordedAt, received, _options.ClockDriftMinutes);

        await _duty.InsertPingAsync(actor.UserId, session.Id, request.Latitude, request.Longitude,
            request.AccuracyM, recordedAt, received, flagged);
    }

    public async Task<IReadOnlyList<CurrentLocationDto>> CurrentAsync(Actor viewer)
    {
        // Every request for current locations is written to the request log with the user and the time.
        _logger.LogInformation("Current locations viewed by user {UserId} ({Role}) at {ViewedAt:O}",
            viewer.UserId, viewer.Role, _clock.UtcNow);

        var now = _clock.UtcNow;
        var rows = await _duty.ListCurrentAsync();
        return rows.Select(row =>
        {
            int? age = row.ReceivedAt == null ? null : (int)Math.Max(0, (now - row.ReceivedAt.Value).TotalSeconds);
            return new CurrentLocationDto
            {
                UserId = row.UserId,
                Name = row.Name,
                SessionId = row.SessionId,
                OnDutySince = row.SessionStartedAt,
                Latitude = row.Latitude == null ? null : (double)row.Latitude.Value,
                Longitude = row.Longitude == null ? null : (double)row.Longitude.Value,
                AccuracyM = row.AccuracyM == null ? null : (double)row.AccuracyM.Value,
                LastSeen = row.ReceivedAt,
                AgeSeconds = age,
                // A position older than 2 minutes is drawn grey with its age; no position at all counts as stale too.
                IsStale = age == null || age > StaleAfterSeconds,
                Job = row.JobId == null
                    ? null
                    : new StartedJobRefDto { JobId = row.JobId.Value, Title = row.JobTitle ?? "", Site = row.JobSite ?? "" }
            };
        }).ToList();
    }
}
