using SolarTrack.Api.Infrastructure;
using SolarTrack.Api.Models;

namespace SolarTrack.Api.Services;

public static class TimeContextFactory
{
    /// <summary>The local-time values the dashboard and filtered lists need, worked out once from the clock.</summary>
    public static TimeContext Build(IClock clock)
    {
        var nowLocal = clock.LocalNow;
        var today = DateOnly.FromDateTime(nowLocal);
        var dayStartLocal = today.ToDateTime(TimeOnly.MinValue);
        return new TimeContext
        {
            Today = today,
            NowLocal = nowLocal,
            AtRiskCutoff = nowLocal.AddMinutes(-15),
            DayStartUtc = clock.ToUtc(dayStartLocal),
            DayEndUtc = clock.ToUtc(dayStartLocal.AddDays(1))
        };
    }
}
