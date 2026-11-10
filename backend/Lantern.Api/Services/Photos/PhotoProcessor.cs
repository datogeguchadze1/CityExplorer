using System.Numerics;
using System.Security.Cryptography;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace Lantern.Api.Services.Photos;

/// <summary>A photo after processing: a clean JPEG plus fingerprints for spotting reuse.</summary>
public sealed record ProcessedPhoto(byte[] Jpeg, string Sha256, long PHash, int Width, int Height);

/// <summary>The upload is not a usable photo (not an image, damaged, too large, animated).</summary>
public sealed class InvalidPhotoException(string message, Exception? inner = null) : Exception(message, inner);

public static class PhotoProcessor
{
    public const int MaxBytes = 8 * 1024 * 1024;
    public const int MaxSide = 1280;

    /// <summary>Refuse absurdly large images before decoding them (a small file can describe a huge picture).</summary>
    public const long MaxPixels = 40_000_000;

    /// <summary>
    /// Decodes the upload, turns it upright, shrinks it to at most 1280 px, drops ALL metadata (EXIF, including the
    /// phone's GPS position), and re-encodes it as JPEG. The result is what gets checked, fingerprinted and stored.
    /// </summary>
    public static async Task<ProcessedPhoto> ProcessAsync(Stream input, CancellationToken ct = default, long maxPixels = MaxPixels)
    {
        try
        {
            using var buffer = new MemoryStream();
            await input.CopyToAsync(buffer, ct);
            if (buffer.Length == 0) throw new InvalidPhotoException("The file is empty.");
            if (buffer.Length > MaxBytes) throw new InvalidPhotoException("The photo is larger than 8 MB.");

            buffer.Position = 0;
            var info = await Image.IdentifyAsync(buffer, ct);
            if ((long)info.Width * info.Height > maxPixels) throw new InvalidPhotoException("The picture is too large.");
            if (info.FrameMetadataCollection.Count > 1) throw new InvalidPhotoException("Animated images are not accepted.");

            buffer.Position = 0;
            using var image = await Image.LoadAsync<Rgb24>(buffer, ct);
            image.Mutate(x => x.AutoOrient());
            if (Math.Max(image.Width, image.Height) > MaxSide)
                image.Mutate(x => x.Resize(new ResizeOptions { Size = new Size(MaxSide, MaxSide), Mode = ResizeMode.Max }));

            image.Metadata.ExifProfile = null;
            image.Metadata.IccProfile = null;
            image.Metadata.IptcProfile = null;
            image.Metadata.XmpProfile = null;

            using var output = new MemoryStream();
            await image.SaveAsJpegAsync(output, new JpegEncoder { Quality = 82 }, ct);
            var jpeg = output.ToArray();

            return new ProcessedPhoto(
                jpeg,
                Convert.ToHexString(SHA256.HashData(jpeg)).ToLowerInvariant(),
                PerceptualHash.Compute(image),
                image.Width,
                image.Height);
        }
        catch (InvalidPhotoException)
        {
            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new InvalidPhotoException("That file is not a photo we can read.", ex);
        }
    }
}

/// <summary>A 64-bit "difference hash": similar pictures (resized, recompressed) give hashes a few bits apart.</summary>
public static class PerceptualHash
{
    public static long Compute(Image<Rgb24> source)
    {
        using var small = source.Clone(x => x.Resize(9, 8).Grayscale());
        ulong hash = 0;
        var bit = 0;
        small.ProcessPixelRows(rows =>
        {
            for (var y = 0; y < 8; y++)
            {
                var row = rows.GetRowSpan(y);
                for (var x = 0; x < 8; x++)
                {
                    if (Luma(row[x]) > Luma(row[x + 1])) hash |= 1UL << bit;
                    bit++;
                }
            }
        });
        return unchecked((long)hash);
    }

    private static int Luma(Rgb24 p) => (p.R * 299 + p.G * 587 + p.B * 114) / 1000;

    /// <summary>How many of the 64 bits differ (0 = identical picture).</summary>
    public static int Distance(long a, long b) => BitOperations.PopCount(unchecked((ulong)(a ^ b)));
}
