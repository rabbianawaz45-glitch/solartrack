using Microsoft.Extensions.Options;

namespace SolarTrack.Api.Infrastructure;

/// <summary>
/// Time in one place. Everything is stored in UTC; job dates and windows are local (Lahore) time.
/// </summary>
public interface IClock
{
    DateTime UtcNow { get; }
    TimeSpan Offset { get; }
    DateTime LocalNow { get; }
    DateOnly LocalToday { get; }
    DateTime ToLocal(DateTime utc);
    DateTime ToUtc(DateTime local);
}

public class SystemClock : IClock
{
    public SystemClock(IOptions<AppOptions> options)
    {
        Offset = TimeSpan.FromHours(options.Value.UtcOffsetHours);
    }

    public TimeSpan Offset { get; }
    public DateTime UtcNow => DateTime.UtcNow;
    public DateTime LocalNow => ToLocal(UtcNow);
    public DateOnly LocalToday => DateOnly.FromDateTime(LocalNow);

    public DateTime ToLocal(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Unspecified) + Offset;
    public DateTime ToUtc(DateTime local) => DateTime.SpecifyKind(local - Offset, DateTimeKind.Utc);
}
