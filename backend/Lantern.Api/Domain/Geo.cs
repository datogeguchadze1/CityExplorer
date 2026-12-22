namespace Lantern.Api.Domain;

public static class Geo
{
    private const double EarthRadiusMeters = 6_371_000;

    /// <summary>Great-circle (haversine) distance between two points, in meters.</summary>
    public static double DistanceMeters(double lat1, double lng1, double lat2, double lng2)
    {
        static double Rad(double deg) => deg * Math.PI / 180;
        var dLat = Rad(lat2 - lat1);
        var dLng = Rad(lng2 - lng1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                + Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Sin(dLng / 2) * Math.Sin(dLng / 2);
        return 2 * EarthRadiusMeters * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }

    /// <summary>A lat/lng box that surely contains every point within <paramref name="meters"/> of the centre.</summary>
    public static (double MinLat, double MaxLat, double MinLng, double MaxLng) BoundingBox(double lat, double lng, double meters)
    {
        var dLat = meters / 111_320.0;
        var cos = Math.Max(0.01, Math.Cos(lat * Math.PI / 180));
        var dLng = meters / (111_320.0 * cos);
        return (lat - dLat, lat + dLat, lng - dLng, lng + dLng);
    }

    public static bool IsValid(double lat, double lng) =>
        lat is >= -90 and <= 90 && lng is >= -180 and <= 180 && !double.IsNaN(lat) && !double.IsNaN(lng);
}

/// <summary>
/// "Today" for gameplay is the calendar day in Georgia. Georgia has used a fixed UTC+4 since 2005
/// (no daylight saving), so a fixed offset is exact and avoids time-zone database differences between machines.
/// </summary>
public static class GeorgiaTime
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(4);

    public static DateOnly Today(TimeProvider clock) =>
        DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime + Offset);

    /// <summary>The moment a Georgian day begins, in UTC (marked as UTC: PostgreSQL refuses times of an unknown kind).</summary>
    public static DateTime StartOfDayUtc(DateOnly day) =>
        day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc) - Offset;
}
