using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Options;

namespace Lantern.Api.Services.Photos;

public sealed class SupabaseStorageOptions
{
    /// <summary>The project's address, e.g. https://abcd.supabase.co</summary>
    public string Url { get; set; } = "";

    /// <summary>A secret key (sb_secret_...) or the older service_role key. Server only: it bypasses every access rule.</summary>
    public string SecretKey { get; set; } = "";

    public string Bucket { get; set; } = "photos";
}

/// <summary>
/// Proof photos in a private Supabase Storage bucket (no public access: photos are only ever read back through the API).
/// The bucket is created, private, the first time a photo is saved.
/// </summary>
public sealed class SupabasePhotoStore(IHttpClientFactory clients, IOptions<SupabaseStorageOptions> options) : IPhotoStore
{
    public const string HttpClientName = "supabase-storage";

    private SupabaseStorageOptions Settings => options.Value;

    public async Task<string> SaveAsync(Guid userId, Guid submissionId, string kind, byte[] jpeg, CancellationToken ct = default)
    {
        var key = $"{userId:N}/{submissionId:N}-{kind}.jpg";

        HttpRequestMessage Upload()
        {
            var content = new ByteArrayContent(jpeg);
            content.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            return Request(HttpMethod.Post, $"object/{Settings.Bucket}/{key}", content);
        }

        var response = await SendAsync(Upload(), ct);
        if (await IsMissingAsync(response, ct)) // the only thing that can be missing on an upload is the bucket
        {
            response.Dispose();
            await CreateBucketAsync(ct);
            response = await SendAsync(Upload(), ct);
        }
        using (response) await EnsureSuccessAsync(response, "save a photo", ct);
        return key;
    }

    public async Task<byte[]?> ReadAsync(string key, CancellationToken ct = default)
    {
        using var response = await SendAsync(Request(HttpMethod.Get, $"object/authenticated/{Settings.Bucket}/{key}"), ct);
        if (await IsMissingAsync(response, ct)) return null;
        await EnsureSuccessAsync(response, "read a photo", ct);
        return await response.Content.ReadAsByteArrayAsync(ct);
    }

    public async Task DeleteAsync(string key, CancellationToken ct = default)
    {
        // The bulk form answers 200 when the photo is already gone, so deleting twice is harmless.
        var body = JsonContent.Create(new { prefixes = new[] { key } });
        using var response = await SendAsync(Request(HttpMethod.Delete, $"object/{Settings.Bucket}", body), ct);
        if (await IsMissingAsync(response, ct)) return;
        await EnsureSuccessAsync(response, "delete a photo", ct);
    }

    private async Task CreateBucketAsync(CancellationToken ct)
    {
        var body = JsonContent.Create(new { id = Settings.Bucket, name = Settings.Bucket, @public = false });
        using var response = await SendAsync(Request(HttpMethod.Post, "bucket", body), ct);
        if (response.StatusCode == HttpStatusCode.Conflict) return;
        if (!response.IsSuccessStatusCode && (await response.Content.ReadAsStringAsync(ct)).Contains("\"409\"")) return; // another request created it first
        await EnsureSuccessAsync(response, "create the photo bucket", ct);
    }

    private Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
        clients.CreateClient(HttpClientName).SendAsync(request, ct);

    private HttpRequestMessage Request(HttpMethod method, string path, HttpContent? content = null)
    {
        if (string.IsNullOrWhiteSpace(Settings.Url) || string.IsNullOrWhiteSpace(Settings.SecretKey))
            throw new InvalidOperationException("Storage:Supabase:Url and Storage:Supabase:SecretKey must be set.");

        var request = new HttpRequestMessage(method, $"{Settings.Url.TrimEnd('/')}/storage/v1/{path}") { Content = content };
        request.Headers.Add("apikey", Settings.SecretKey);
        // The older service_role key is a JWT and is also expected here; Supabase accepts the new keys in "apikey" only.
        if (Settings.SecretKey.StartsWith("eyJ", StringComparison.Ordinal))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Settings.SecretKey);
        return request;
    }

    /// <summary>Storage reports "not found" as a 404, or as a 400 whose body carries statusCode "404".</summary>
    private static async Task<bool> IsMissingAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.StatusCode == HttpStatusCode.NotFound) return true;
        if (response.StatusCode != HttpStatusCode.BadRequest) return false;
        await response.Content.LoadIntoBufferAsync(ct);
        return (await response.Content.ReadAsStringAsync(ct)).Contains("\"404\"");
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, string what, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode) return;
        var body = await response.Content.ReadAsStringAsync(ct);
        throw new HttpRequestException(
            $"Supabase Storage could not {what}: {(int)response.StatusCode} {(body.Length > 300 ? body[..300] : body)}", null, response.StatusCode);
    }
}
