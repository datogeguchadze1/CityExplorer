using Lantern.Api.Data.Entities;

namespace Lantern.Api.Dtos;

public static class Mapping
{
    /// <summary>If one language is missing, show the other instead of an empty string.</summary>
    private static Localized Pick(string ka, string en) =>
        new(string.IsNullOrWhiteSpace(ka) ? en : ka, string.IsNullOrWhiteSpace(en) ? ka : en);

    public static PlaceDto ToDto(this Place p) => new(
        p.Id,
        Pick(p.TitleKa, p.TitleEn),
        Pick(p.DescriptionKa, p.DescriptionEn),
        Pick(p.HintKa, p.HintEn),
        p.Category, p.Lat, p.Lng, p.RadiusMeters, p.Source.ToString().ToLowerInvariant());

    public static AdminPlaceDto ToAdminDto(this Place p) => new(
        p.Id, p.CityId, p.Source.ToString().ToLowerInvariant(), p.OsmId,
        p.TitleKa, p.TitleEn, p.DescriptionKa, p.DescriptionEn, p.HintKa, p.HintEn,
        p.Category, p.Lat, p.Lng, p.RadiusMeters, p.IsActive);
}
