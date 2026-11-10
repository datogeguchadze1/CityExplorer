using System.Globalization;
using System.Security.Claims;
using Lantern.Api.Auth;
using Lantern.Api.Data;
using Lantern.Api.Domain;
using Lantern.Api.Services;
using Lantern.Api.Services.Photos;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;

namespace Lantern.Api.Endpoints;

public static class SubmissionEndpoints
{
    public const string RateLimitPolicy = "submit";
    private const long MaxRequestBytes = 20 * 1024 * 1024; // photo + selfie + form fields

    public static void MapSubmissionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api").WithTags("Submissions").RequireAuthorization();
        group.MapPost("/quests/{id:guid}/submit", Submit)
            .RequireRateLimiting(RateLimitPolicy)
            .DisableAntiforgery(); // a Bearer-token API: there is no cookie for an attacker's page to ride on
        group.MapGet("/submissions/{id:guid}/photo", GetPhoto);
    }

    private static bool TryNumber(IFormCollection form, string key, out double value) =>
        double.TryParse(form[key], NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);

    /// <summary>
    /// Multipart form: <c>photo</c> (required), <c>selfie</c> (optional), <c>lat</c>, <c>lng</c> and <c>accuracy</c> (meters).
    /// A business answer (approved or rejected, with a reason) is always a 200; 400/404/503 are for broken requests,
    /// unknown quests and a photo check that could not run.
    /// </summary>
    private static async Task<IResult> Submit(
        Guid id, HttpContext http, ClaimsPrincipal principal, SubmissionService submissions, CancellationToken ct)
    {
        if (principal.GetUserId() is not { } userId) return Results.Unauthorized();

        var request = http.Request;
        if (!request.HasFormContentType)
            return Results.Problem(statusCode: 400, title: "Send the photo as a multipart form.");

        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
            limit.MaxRequestBodySize = MaxRequestBytes;

        IFormCollection form;
        try
        {
            form = await request.ReadFormAsync(ct);
        }
        catch (Exception ex) when (ex is InvalidDataException or BadHttpRequestException or IOException)
        {
            return Results.Problem(statusCode: 400, title: "The upload could not be read (is it too large?).");
        }

        var photoFile = form.Files["photo"];
        if (photoFile is null || photoFile.Length == 0)
            return Results.Problem(statusCode: 400, title: "A photo is required.");
        if (photoFile.Length > PhotoProcessor.MaxBytes)
            return Results.Problem(statusCode: 400, title: "The photo is larger than 8 MB.");
        var selfieFile = form.Files["selfie"];
        if (selfieFile is { Length: > PhotoProcessor.MaxBytes })
            return Results.Problem(statusCode: 400, title: "The selfie is larger than 8 MB.");

        if (!TryNumber(form, "lat", out var lat) || !TryNumber(form, "lng", out var lng) || !Geo.IsValid(lat, lng))
            return Results.Problem(statusCode: 400, title: "A valid position is required (lat and lng).");
        if (!TryNumber(form, "accuracy", out var accuracy) || accuracy < 0)
            return Results.Problem(statusCode: 400, title: "The position accuracy in meters is required.");

        byte[] photo = await ReadAllAsync(photoFile, ct);
        byte[]? selfie = selfieFile is { Length: > 0 } ? await ReadAllAsync(selfieFile, ct) : null;

        try
        {
            var outcome = await submissions.SubmitAsync(userId, id, new SubmitInput(photo, selfie, lat, lng, accuracy), ct);
            return outcome is null ? Results.NotFound() : Results.Ok(outcome);
        }
        catch (VerifierUnavailableException ex)
        {
            return Results.Problem(statusCode: 503, title: ex.Message);
        }
    }

    private static async Task<byte[]> ReadAllAsync(IFormFile file, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await using var stream = file.OpenReadStream();
        await stream.CopyToAsync(buffer, ct);
        return buffer.ToArray();
    }

    /// <summary>A stored proof photo. Only the player who took it and admins can see it; it is never publicly addressable.</summary>
    private static async Task<IResult> GetPhoto(
        Guid id, string? kind, HttpContext http, ClaimsPrincipal principal, LanternDbContext db, IPhotoStore store, CancellationToken ct)
    {
        if (principal.GetUserId() is not { } userId) return Results.Unauthorized();

        var submission = await db.Submissions.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct);
        // Same answer whether it does not exist or is someone else's: do not reveal which ids exist.
        if (submission is null || (submission.UserId != userId && !principal.IsInRole(Roles.Admin)))
            return Results.NotFound();

        var key = string.Equals(kind, "selfie", StringComparison.OrdinalIgnoreCase) ? submission.SelfiePath : submission.PhotoPath;
        var bytes = key is null ? null : await store.ReadAsync(key, ct);
        if (bytes is null) return Results.NotFound();

        http.Response.Headers.CacheControl = "private, no-store";
        return Results.File(bytes, "image/jpeg");
    }
}
