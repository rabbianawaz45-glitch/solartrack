using Microsoft.Extensions.Options;
using SolarTrack.Api.Infrastructure;
using SolarTrack.Api.Models;
using SolarTrack.Api.Repositories;

namespace SolarTrack.Api.Services;

public interface IDutyService
{
    Task<DutyStateDto> StartAsync(Actor actor);
    Task<DutyStateDto> EndAsync(Actor actor, EndDutyRequest request);
    Task<DutyStateDto> CurrentAsync(Actor actor);
    Task<MyDataDto> MyDataAsync(Actor actor);
}

/// <summary>
/// A technician is on duty only while a session is open. These rules, enforced here on the server, are what
/// stops tracking off duty (section 8.1).
/// </summary>
public class DutyService : IDutyService
{
    private readonly IDutyRepository _duty;
    private readonly IClock _clock;
    private readonly AppOptions _options;

    public DutyService(IDutyRepository duty, IClock clock, IOptions<AppOptions> options)
    {
        _duty = duty;
        _clock = clock;
        _options = options.Value;
    }

    public async Task<DutyStateDto> StartAsync(Actor actor)
    {
        // A session can start only on a day when the technician has at least one job for that date.
        var today = _clock.LocalToday;
        if (await _duty.CountOpenJobsForDateAsync(actor.UserId, today) == 0)
        {
            var older = await _duty.CountOpenJobsBeforeAsync(actor.UserId, today);
            var message = older > 0
                ? "You have no job dated today. Your open job is dated earlier, so ask the planner to reschedule it."
                : "You have no job assigned for today, so you cannot go on duty.";
            throw new ApiException(409, "NO_JOB_TODAY", message);
        }

        // Starting while a session is open (for example on a new phone after a lost one) replaces the old session.
        var session = await _duty.StartOrReplaceAsync(actor.UserId, _clock.UtcNow);
        return await StateAsync(actor.UserId, session);
    }

    public async Task<DutyStateDto> EndAsync(Actor actor, EndDutyRequest request)
    {
        // Ending a session that is already ended is success, so a retried (queued) end request is harmless.
        var (effective, _) = ClockRules.ResolveAction(request.ClientActionAt, _clock.UtcNow, null,
            _clock.Offset, _options.ClockDriftMinutes);
        await _duty.EndOpenAsync(actor.UserId, effective, "manual");
        return await StateAsync(actor.UserId, null);
    }

    public async Task<DutyStateDto> CurrentAsync(Actor actor) =>
        await StateAsync(actor.UserId, await _duty.GetOpenAsync(actor.UserId));

    public async Task<MyDataDto> MyDataAsync(Actor actor)
    {
        return new MyDataDto
        {
            LatestPing = await _duty.GetLatestPingAsync(actor.UserId),
            StoredPositions = (await _duty.ListStoredPositionsAsync(actor.UserId)).ToList(),
            OfficeSees =
                "Planners and administrators see only your latest position while you are on duty, on the live map, " +
                "and the distance from the site when you start a job. They never see the positions stored at Start or " +
                "when a report is submitted, and they cannot browse your past positions.",
            KeptFor =
                $"Location pings are deleted after {_options.PingRetentionDays} days. The positions stored at Start and " +
                "report submission are kept with the job as proof of the visit."
        };
    }

    private async Task<DutyStateDto> StateAsync(int userId, DutySessionRecord? session)
    {
        var open = await _duty.CountOpenJobsForDateAsync(userId, _clock.LocalToday);
        return new DutyStateDto
        {
            IsOnDuty = session != null,
            SessionId = session?.Id,
            StartedAt = session?.StartedAt,
            ExpiresAt = session?.StartedAt.AddHours(_options.DutySessionMaxHours),
            OpenJobsToday = open
        };
    }
}
