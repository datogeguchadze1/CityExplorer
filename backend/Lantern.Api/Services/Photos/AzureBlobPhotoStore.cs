using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;

namespace Lantern.Api.Services.Photos;

/// <summary>
/// Proof photos in a private Azure Blob container (no public access: photos are only ever read back through the API).
/// In Azure the app signs in to storage with its managed identity, so there is no storage key to leak.
/// </summary>
public sealed class AzureBlobPhotoStore(BlobContainerClient container) : IPhotoStore
{
    private readonly Lazy<Task> _ensureContainer = new(() => container.CreateIfNotExistsAsync(PublicAccessType.None));

    public async Task<string> SaveAsync(Guid userId, Guid submissionId, string kind, byte[] jpeg, CancellationToken ct = default)
    {
        await _ensureContainer.Value;
        var key = $"{userId:N}/{submissionId:N}-{kind}.jpg";
        await container.GetBlobClient(key).UploadAsync(
            new BinaryData(jpeg),
            new BlobUploadOptions { HttpHeaders = new BlobHttpHeaders { ContentType = "image/jpeg", CacheControl = "private, no-store" } },
            ct);
        return key;
    }

    public async Task<byte[]?> ReadAsync(string key, CancellationToken ct = default)
    {
        try
        {
            var result = await container.GetBlobClient(key).DownloadContentAsync(ct);
            return result.Value.Content.ToArray();
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            return null;
        }
    }

    public async Task DeleteAsync(string key, CancellationToken ct = default) =>
        await container.GetBlobClient(key).DeleteIfExistsAsync(cancellationToken: ct);
}
