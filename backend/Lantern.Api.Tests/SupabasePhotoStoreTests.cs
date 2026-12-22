using System.Net;
using System.Text.Json;
using Lantern.Api.Services.Photos;

namespace Lantern.Api.Tests;

/// <summary>The Supabase Storage photo store, against a fake Supabase that records what it is asked.</summary>
public class SupabasePhotoStoreTests
{
    private sealed record Call(HttpMethod Method, string Path, Dictionary<string, string> Headers, byte[] Body);

    private sealed class FakeSupabase : HttpMessageHandler
    {
        public List<Call> Calls { get; } = new();
        public Dictionary<string, byte[]> Objects { get; } = new();
        public HttpStatusCode BucketAnswer { get; set; } = HttpStatusCode.OK;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = request.Content is null ? [] : await request.Content.ReadAsByteArrayAsync(ct);
            var headers = request.Headers.Concat(request.Content?.Headers ?? Enumerable.Empty<KeyValuePair<string, IEnumerable<string>>>())
                .ToDictionary(h => h.Key.ToLowerInvariant(), h => string.Join(",", h.Value));
            var path = request.RequestUri!.AbsolutePath;
            Calls.Add(new Call(request.Method, path, headers, body));

            if (path == "/storage/v1/bucket") return new HttpResponseMessage(BucketAnswer);
            const string obj = "/storage/v1/object/", authenticated = "/storage/v1/object/authenticated/";
            if (request.Method == HttpMethod.Get && path.StartsWith(authenticated))
                return Objects.TryGetValue(path[authenticated.Length..], out var bytes)
                    ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) }
                    : new HttpResponseMessage(HttpStatusCode.NotFound);
            if (request.Method == HttpMethod.Post && path.StartsWith(obj)) { Objects[path[obj.Length..]] = body; return new HttpResponseMessage(HttpStatusCode.OK); }
            if (request.Method == HttpMethod.Delete && path.StartsWith(obj))
                return new HttpResponseMessage(Objects.Remove(path[obj.Length..]) ? HttpStatusCode.OK : HttpStatusCode.NotFound);
            return new HttpResponseMessage(HttpStatusCode.InternalServerError);
        }
    }

    private static (SupabasePhotoStore Store, FakeSupabase Fake) Create(string key = "sb_secret_test")
    {
        var fake = new FakeSupabase();
        var store = new SupabasePhotoStore(new HttpClient(fake), new SupabaseStorageOptions { Url = "https://demo.supabase.co/", SecretKey = key, Bucket = "photos" });
        return (store, fake);
    }

    [Fact]
    public async Task A_photo_is_saved_read_and_deleted_in_a_private_bucket()
    {
        var (store, fake) = Create();
        var user = Guid.NewGuid();
        var submission = Guid.NewGuid();
        byte[] jpeg = [0xFF, 0xD8, 1, 2, 3];

        var key = await store.SaveAsync(user, submission, "photo", jpeg);
        Assert.Equal($"{user:N}/{submission:N}-photo.jpg", key);

        // The bucket is created first, and never public.
        var bucket = fake.Calls.First();
        Assert.Equal("/storage/v1/bucket", bucket.Path);
        using (var json = JsonDocument.Parse(bucket.Body)) Assert.False(json.RootElement.GetProperty("public").GetBoolean());

        var upload = fake.Calls.Last();
        Assert.Equal(HttpMethod.Post, upload.Method);
        Assert.Equal($"/storage/v1/object/photos/{key}", upload.Path);
        Assert.Equal("image/jpeg", upload.Headers["content-type"]);
        Assert.Equal("sb_secret_test", upload.Headers["apikey"]);
        Assert.False(upload.Headers.ContainsKey("authorization")); // a new secret key is not a JWT

        Assert.Equal(jpeg, await store.ReadAsync(key));
        await store.DeleteAsync(key);
        Assert.Null(await store.ReadAsync(key));
        await store.DeleteAsync(key); // deleting twice is fine

        // A second photo does not try to create the bucket again.
        await store.SaveAsync(user, Guid.NewGuid(), "selfie", jpeg);
        Assert.Single(fake.Calls, c => c.Path == "/storage/v1/bucket");
    }

    [Fact]
    public async Task An_existing_bucket_is_fine_and_a_legacy_key_is_also_sent_as_a_bearer_token()
    {
        var (store, fake) = Create("eyJhbGciOiJIUzI1NiJ9.legacy.key");
        fake.BucketAnswer = HttpStatusCode.Conflict;

        await store.SaveAsync(Guid.NewGuid(), Guid.NewGuid(), "photo", [1]);
        Assert.Equal("Bearer eyJhbGciOiJIUzI1NiJ9.legacy.key", fake.Calls.Last().Headers["authorization"]);
    }

    [Fact]
    public async Task A_failed_bucket_check_is_retried_with_the_next_photo()
    {
        var (store, fake) = Create();
        fake.BucketAnswer = HttpStatusCode.ServiceUnavailable;
        await Assert.ThrowsAsync<HttpRequestException>(() => store.SaveAsync(Guid.NewGuid(), Guid.NewGuid(), "photo", [1]));

        fake.BucketAnswer = HttpStatusCode.OK;
        await store.SaveAsync(Guid.NewGuid(), Guid.NewGuid(), "photo", [1]);
        Assert.Equal(2, fake.Calls.Count(c => c.Path == "/storage/v1/bucket"));
    }

    [Theory]
    [InlineData("../other/x.jpg")]
    [InlineData("a/../../b")]
    [InlineData("just-a-file.jpg")]
    [InlineData("")]
    public async Task Keys_outside_the_expected_shape_are_never_sent(string key)
    {
        var (store, fake) = Create();
        Assert.Null(await store.ReadAsync(key));
        await store.DeleteAsync(key);
        Assert.Empty(fake.Calls);
    }
}
