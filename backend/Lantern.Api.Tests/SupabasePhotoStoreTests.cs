using System.Net;
using System.Text;
using Lantern.Api.Services.Photos;
using Microsoft.Extensions.Options;

namespace Lantern.Api.Tests;

/// <summary>The photo store against a fake Supabase Storage that answers the way the real one does.</summary>
public class SupabasePhotoStoreTests
{
    private sealed class FakeStorage : HttpMessageHandler, IHttpClientFactory
    {
        public bool BucketExists;
        public HttpStatusCode? Fail;
        public readonly Dictionary<string, byte[]> Files = [];
        public readonly List<HttpRequestMessage> Requests = [];
        public string BucketBody = "";

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
            new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request);
            if (Fail is { } status) return Json(status, """{"message":"no"}""");
            var path = request.RequestUri!.AbsolutePath;
            const string upload = "/storage/v1/object/photos/", read = "/storage/v1/object/authenticated/photos/";

            if (request.Method == HttpMethod.Post && path == "/storage/v1/bucket")
            {
                BucketBody = await request.Content!.ReadAsStringAsync(ct);
                BucketExists = true;
                return Json(HttpStatusCode.OK, """{"name":"photos"}""");
            }
            if (request.Method == HttpMethod.Post && path.StartsWith(upload))
            {
                if (!BucketExists) return Json(HttpStatusCode.BadRequest, """{"statusCode":"404","error":"Bucket not found","message":"Bucket not found"}""");
                Files[path[upload.Length..]] = await request.Content!.ReadAsByteArrayAsync(ct);
                return Json(HttpStatusCode.OK, "{}");
            }
            if (request.Method == HttpMethod.Get && path.StartsWith(read))
                return Files.TryGetValue(path[read.Length..], out var bytes)
                    ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) }
                    : Json(HttpStatusCode.BadRequest, """{"statusCode":"404","error":"not_found","message":"Object not found"}""");
            if (request.Method == HttpMethod.Delete)
            {
                var body = System.Text.Json.JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
                foreach (var key in body.RootElement.GetProperty("prefixes").EnumerateArray()) Files.Remove(key.GetString()!);
                return Json(HttpStatusCode.OK, "[]");
            }
            return new HttpResponseMessage(HttpStatusCode.MethodNotAllowed);
        }
    }

    private static SupabasePhotoStore Store(FakeStorage fake, string key = "sb_secret_test") =>
        new(fake, Options.Create(new SupabaseStorageOptions { Url = "https://project.supabase.co/", SecretKey = key }));

    [Fact]
    public async Task A_photo_can_be_saved_read_and_deleted_and_the_missing_bucket_is_created_private()
    {
        var fake = new FakeStorage();
        var store = Store(fake);

        var key = await store.SaveAsync(Guid.NewGuid(), Guid.NewGuid(), "photo", [1, 2, 3]);

        Assert.Contains("\"public\":false", fake.BucketBody);
        Assert.Equal([1, 2, 3], await store.ReadAsync(key));
        await store.DeleteAsync(key);
        Assert.Null(await store.ReadAsync(key));
        await store.DeleteAsync(key); // a second delete is harmless
    }

    [Fact]
    public async Task New_keys_travel_only_as_apikey_and_old_jwt_keys_also_as_a_bearer_token()
    {
        var fake = new FakeStorage { BucketExists = true };
        await Store(fake).ReadAsync("a");
        await Store(fake, "eyJold").ReadAsync("a");

        Assert.Equal("sb_secret_test", fake.Requests[0].Headers.GetValues("apikey").Single());
        Assert.Null(fake.Requests[0].Headers.Authorization);
        Assert.Equal("Bearer eyJold", fake.Requests[1].Headers.Authorization!.ToString());
    }

    [Fact]
    public async Task An_outage_or_a_wrong_key_is_an_error_never_a_missing_photo()
    {
        var store = Store(new FakeStorage { Fail = HttpStatusCode.Forbidden });

        await Assert.ThrowsAsync<HttpRequestException>(() => store.SaveAsync(Guid.NewGuid(), Guid.NewGuid(), "photo", [1]));
        await Assert.ThrowsAsync<HttpRequestException>(() => store.ReadAsync("a"));
        await Assert.ThrowsAsync<HttpRequestException>(() => store.DeleteAsync("a"));
    }
}
