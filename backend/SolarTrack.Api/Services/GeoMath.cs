namespace SolarTrack.Api.Services;

/// <summary>The arrival check (section 8.4).</summary>
public static class GeoMath
{
    private const double EarthRadiusMeters = 6_371_000;

    /// <summary>Great-circle distance in metres (haversine).</summary>
    public static double DistanceMeters(double lat1, double lon1, double lat2, double lon2)
    {
        double ToRad(double d) => d * Math.PI / 180.0;

        var dLat = ToRad(lat2 - lat1);
        var dLon = ToRad(lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(ToRad(lat1)) * Math.Cos(ToRad(lat2)) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return EarthRadiusMeters * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }

    /// <summary>
    /// The effective threshold is the larger of the configured value and twice the reported GPS accuracy,
    /// so poor accuracy widens it.
    /// </summary>
    public static double EffectiveThreshold(double configuredMeters, double? accuracyMeters) =>
        Math.Max(configuredMeters, 2 * (accuracyMeters ?? 0));

    public static bool IsFarFromSite(double distanceMeters, double configuredMeters, double? accuracyMeters) =>
        distanceMeters > EffectiveThreshold(configuredMeters, accuracyMeters);
}
