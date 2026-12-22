using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Lantern.Api.Services.Photos;

/// <summary>Settings for <see cref="SupabasePhotoStore"/> (section <c>Storage:Supabase</c>).</summary>
public sealed class SupabaseStorageOptions
{
    /// <summary>The project's address, e.g. https://abcd.supabase.co.</summary>
    public string Url { get; set; } = "";

    /// <summary>
    /// A server-only key: the new "secret" key (sb_secret_...) or the legacy service_role key. It bypasses Supabase's access
    /// rules, so it must never reach the browser; it only lives in the API's settings.
    /// </summary>
    public string SecretKey { get; set; } = "";

    /// <summary>A private bucket (created on first use if missing).</summary>
    public string Bucket { get; set; } = "photos";
}

/// <summary>
/// Proof photos in a private Supabase Storage bucket, through Supabase's storage API. The bucket is never public: photos are
/// only ever read back through this API (owner or admin), exactly like the disk and Azure stores.
/// </summary>
public sealed class SupabasePhotoStore : IPhotoStore
{
    private readonly HttpClient _http;
    private readonly string _bucket;
    private Lazy<Task> _ensureBucket;

    public SupabasePhotoStore(HttpClient http, SupabaseStorageOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.Url)) throw new InvalidOperationException("Storage:Supabase:Url is not set.");
        if (string.IsNullOrWhiteSpace(options.SecretKey)) throw new InvalidOperationException("Storage:Supabase:SecretKey is not set.");

        _http = http;
        _http.BaseAddress = new Uri(options.Url.TrimEnd('/') + "/storage/v1/");
        _http.DefaultRequestHeaders.Add("apikey", options.SecretKey);
        // The legacy service_role key is a JWT and is also sent as a bearer token; the new sb_secret_ keys only go in "apikey".
        if (options.SecretKey.StartsWith("eyJ", StringComparison.Ordinal))
            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", options.SecretKey);
        _bucket = string.IsNullOrWhiteSpace(options.Bucket) ? "photos" : options.Bucket;
        _ensureBucket = new Lazy<Task>(EnsureBucketAsync);
    }

    /// <summary>Keys are always "&lt;user&gt;/&lt;submission&gt;-&lt;kind&gt;.jpg"; anything else (.., empty parts) is refused.</summary>
    private static bool IsValidKey(string key) =>
        !string.IsNullOrWhiteSpace(key) && key.Split('/') is { Length: 2 } parts && parts.All(p => p.Length > 0 && p != "." && p != "..");

    /// <summary>"&lt;bucket&gt;/&lt;key&gt;", each part escaped for the URL.</summary>
    private string Location(string key) =>
        Uri.EscapeDataString(_bucket) + "/" + string.Join('/', key.Split('/').Select(Uri.EscapeDataString));

    private async Task EnsureBucketAsync()
    {
        using var response = await _http.PostAsJsonAsync("bucket", new { id = _bucket, name = _bucket, @public = false });
        // 200: created. 400/409: it already exists (Supabase answers either, depending on the version).
        if (response.IsSuccessStatusCode || response.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.BadRequest) return;
        response.EnsureSuccessStatusCode();
    }

    public async Task<string> SaveAsync(Guid userId, Guid submissionId, string kind, byte[] jpeg, CancellationToken ct = default)
    {
        var ensure = _ensureBucket;
        try
        {
            await ensure.Value;
        }
        catch
        {
            // Try again with the next photo rather than remembering the failure for the life of the app.
            Interlocked.CompareExchange(ref _ensureBucket, new Lazy<Task>(EnsureBucketAsync), ensure);
            throw;
        }

        var key = $"{userId:N}/{submissionId:N}-{kind}.jpg";
        using var content = new ByteArrayContent(jpeg);
        content.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        using var request = new HttpRequestMessage(HttpMethod.Post, "object/" + Location(key)) { Content = content };
        request.Headers.Add("x-upsert", "true");
        request.Headers.Add("cache-control", "private, no-store");
        using var response = await _http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        return key;
    }

    public async Task<byte[]?> ReadAsync(string key, CancellationToken ct = default)
    {
        if (!IsValidKey(key)) return null;
        using var response = await _http.GetAsync("object/authenticated/" + Location(key), ct);
        // Supabase reports a missing object as 404, or as 400 ("not_found") in some versions.
        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsByteArrayAsync(ct);
    }

    public async Task DeleteAsync(string key, CancellationToken ct = default)
    {
        if (!IsValidKey(key)) return;
        using var response = await _http.DeleteAsync("object/" + Location(key), ct);
        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest) return; // already gone
        response.EnsureSuccessStatusCode();
    }
}
