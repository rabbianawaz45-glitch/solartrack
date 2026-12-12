namespace SolarTrack.Api.Services;

/// <summary>
/// "Phone clock is wrong" (section 9). A phone time is accepted if it is not later than the server time
/// (allowing a few minutes of drift) and, for a status change, not before the job's date. Pings must also be
/// within a few minutes of server time. Otherwise the server time is used and the entry is flagged.
/// </summary>
public static class ClockRules
{
    public static (DateTime Effective, bool Flagged) ResolveAction(
        DateTime? clientUtc, DateTime receivedUtc, DateOnly? notBeforeLocalDate, TimeSpan localOffset, int driftMinutes)
    {
        if (clientUtc == null) return (receivedUtc, false);

        var client = DateTime.SpecifyKind(clientUtc.Value, DateTimeKind.Utc);
        if (client > receivedUtc.AddMinutes(driftMinutes)) return (receivedUtc, true);

        if (notBeforeLocalDate != null && DateOnly.FromDateTime(client + localOffset) < notBeforeLocalDate.Value)
        {
            return (receivedUtc, true);
        }

        return (client, false);
    }

    public static (DateTime Effective, bool Flagged) ResolvePing(DateTime? clientUtc, DateTime receivedUtc, int driftMinutes)
    {
        if (clientUtc == null) return (receivedUtc, true);

        var client = DateTime.SpecifyKind(clientUtc.Value, DateTimeKind.Utc);
        var drift = TimeSpan.FromMinutes(driftMinutes);
        if (client > receivedUtc + drift || client < receivedUtc - drift) return (receivedUtc, true);

        return (client, false);
    }
}
