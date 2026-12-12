namespace SolarTrack.Api.Infrastructure;

/// <summary>Business settings (section "App" in appsettings). Every value has a sensible default.</summary>
public class AppOptions
{
    /// <summary>All crews are in one time zone, Pakistan Standard Time (UTC+5, no daylight saving).</summary>
    public int UtcOffsetHours { get; set; } = 5;

    /// <summary>Arrival check: a Start farther than this from the site is flagged (section 8.4).</summary>
    public double ArrivalThresholdMeters { get; set; } = 200;

    /// <summary>Location pings are deleted after this many days (section 8.1).</summary>
    public int PingRetentionDays { get; set; } = 30;

    /// <summary>Duty sessions are deleted after this many months (section 8.1).</summary>
    public int DutySessionRetentionMonths { get; set; } = 12;

    /// <summary>Deactivated users are anonymised when their last job is older than this many months.</summary>
    public int FormerUserMonths { get; set; } = 12;

    /// <summary>A duty session closes automatically after this many hours.</summary>
    public int DutySessionMaxHours { get; set; } = 12;

    /// <summary>How far a phone clock may differ from the server before the phone time is not trusted.</summary>
    public int ClockDriftMinutes { get; set; } = 5;

    /// <summary>Largest accepted photo or signature, in bytes (10 MB).</summary>
    public int MaxFileBytes { get; set; } = 10 * 1024 * 1024;

    /// <summary>Where photos and signatures are stored. Outside the web root. Relative to the API project folder.</summary>
    public string StoragePath { get; set; } = "../storage";

    public bool MaintenanceEnabled { get; set; } = true;
    public int MaintenanceIntervalMinutes { get; set; } = 5;
}
