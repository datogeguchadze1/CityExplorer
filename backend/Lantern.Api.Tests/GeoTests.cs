using Lantern.Api.Domain;
using Microsoft.Extensions.Time.Testing;

namespace Lantern.Api.Tests;

public class GeoTests
{
    [Fact]
    public void Identical_points_are_zero_meters_apart()
    {
        Assert.Equal(0, Geo.DistanceMeters(41.71, 44.793, 41.71, 44.793), 3);
    }

    [Fact]
    public void One_hundredth_of_a_degree_of_latitude_is_about_1112_meters()
    {
        var meters = Geo.DistanceMeters(41.70, 44.80, 41.71, 44.80);

        Assert.InRange(meters, 1100, 1125);
    }

    [Fact]
    public void Distance_is_the_same_in_both_directions()
    {
        var there = Geo.DistanceMeters(41.7151, 44.793, 41.6168, 41.6367);
        var back = Geo.DistanceMeters(41.6168, 41.6367, 41.7151, 44.793);

        Assert.Equal(there, back, 6);
    }

    [Fact]
    public void Tbilisi_to_the_old_Rustavi_centre_is_about_25_kilometers()
    {
        var tbilisi = Cities.Get("tbilisi");

        var meters = Geo.DistanceMeters(tbilisi.Lat, tbilisi.Lng, 41.55, 45.0); // Rustavi, not a playable city right now

        Assert.InRange(meters, 23_000, 27_000);
    }

    [Theory]
    [InlineData("rustavi")]
    [InlineData("batumi")]
    public void Only_Tbilisi_is_playable_for_now(string id) => Assert.False(Cities.IsKnown(id));

    [Theory]
    [InlineData(41.7, 44.8, true)]
    [InlineData(-90, -180, true)]
    [InlineData(91, 0, false)]
    [InlineData(0, 181, false)]
    [InlineData(double.NaN, 0, false)]
    [InlineData(0, double.NaN, false)]
    public void Positions_are_validated(double lat, double lng, bool expected)
    {
        Assert.Equal(expected, Geo.IsValid(lat, lng));
    }

    [Fact]
    public void The_bounding_box_contains_everything_within_the_radius()
    {
        const double lat = 41.71, lng = 44.793, radius = 9_000;
        var box = Geo.BoundingBox(lat, lng, radius);

        // A point just inside the radius due north, and one due east.
        var north = lat + 8_900 / 111_320.0;
        var east = lng + 8_900 / (111_320.0 * Math.Cos(lat * Math.PI / 180));

        Assert.InRange(north, box.MinLat, box.MaxLat);
        Assert.InRange(east, box.MinLng, box.MaxLng);
        Assert.InRange(lat, box.MinLat, box.MaxLat);
        Assert.InRange(lng, box.MinLng, box.MaxLng);
    }

    [Theory]
    [InlineData("tbilisi")]
    public void Every_city_centre_lies_inside_its_own_bounding_box(string id)
    {
        var city = Cities.Get(id);

        Assert.InRange(city.Lat, city.South, city.North);
        Assert.InRange(city.Lng, city.West, city.East);
    }

    [Fact]
    public void Unknown_cities_fall_back_to_the_default()
    {
        Assert.False(Cities.IsKnown("paris"));
        Assert.Equal(Cities.Default, Cities.Get("paris").Id);
        Assert.Equal(Cities.Default, Cities.Get(null).Id);
    }
}

public class GeorgiaTimeTests
{
    [Theory]
    [InlineData("2026-11-10T00:00:00Z", "2026-11-10")]
    [InlineData("2026-11-10T19:59:59Z", "2026-11-10")] // 23:59:59 in Georgia
    [InlineData("2026-11-10T20:00:00Z", "2026-11-11")] // midnight in Georgia
    [InlineData("2026-06-30T19:59:59Z", "2026-06-30")] // summer: same offset, no daylight saving
    [InlineData("2026-06-30T20:00:00Z", "2026-07-01")]
    [InlineData("2026-12-31T20:00:00Z", "2027-01-01")] // across a year boundary
    public void The_day_changes_at_midnight_Georgian_time(string utcNow, string expectedDate)
    {
        var clock = new FakeTimeProvider(DateTimeOffset.Parse(utcNow));

        Assert.Equal(DateOnly.Parse(expectedDate), GeorgiaTime.Today(clock));
    }
}
