namespace Lantern.Api.Services.Photos;

/// <summary>Where approved proof photos are kept. Photos are private: they are only ever read back through the API.</summary>
public interface IPhotoStore
{
    /// <summary>Saves a JPEG and returns the key to read or delete it later. <paramref name="kind"/> is "photo" or "selfie".</summary>
    Task<string> SaveAsync(Guid userId, Guid submissionId, string kind, byte[] jpeg, CancellationToken ct = default);

    Task<byte[]?> ReadAsync(string key, CancellationToken ct = default);

    Task DeleteAsync(string key, CancellationToken ct = default);
}

/// <summary>Development storage on local disk (folder <c>Storage:PhotosPath</c>, default App_Data/photos, not in git).</summary>
public sealed class LocalDiskPhotoStore(IConfiguration config, IHostEnvironment environment) : IPhotoStore
{
    private string Root
    {
        get
        {
            var configured = config["Storage:PhotosPath"];
            var path = string.IsNullOrWhiteSpace(configured) ? "App_Data/photos" : configured;
            return Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(environment.ContentRootPath, path));
        }
    }

    /// <summary>Resolves a key to a file inside the storage folder, refusing anything that would escape it.</summary>
    private string? Resolve(string key)
    {
        var root = Root;
        var full = Path.GetFullPath(Path.Combine(root, key));
        return full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ? full : null;
    }

    public async Task<string> SaveAsync(Guid userId, Guid submissionId, string kind, byte[] jpeg, CancellationToken ct = default)
    {
        var key = $"{userId:N}/{submissionId:N}-{kind}.jpg";
        var path = Resolve(key) ?? throw new InvalidOperationException("Invalid storage key.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllBytesAsync(path, jpeg, ct);
        return key;
    }

    public async Task<byte[]?> ReadAsync(string key, CancellationToken ct = default)
    {
        var path = Resolve(key);
        return path is not null && File.Exists(path) ? await File.ReadAllBytesAsync(path, ct) : null;
    }

    public Task DeleteAsync(string key, CancellationToken ct = default)
    {
        var path = Resolve(key);
        if (path is not null && File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }
}
