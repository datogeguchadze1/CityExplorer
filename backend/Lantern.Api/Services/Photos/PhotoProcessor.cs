using System.Numerics;
using System.Security.Cryptography;
using SkiaSharp;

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

    private static readonly SKSamplingOptions Smooth = new(SKCubicResampler.Mitchell);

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

            using var data = SKData.CreateCopy(buffer.ToArray());
            using var codec = SKCodec.Create(data) ?? throw new InvalidPhotoException("That file is not a photo we can read.");
            var info = codec.Info;
            if (info.Width <= 0 || info.Height <= 0) throw new InvalidPhotoException("That file is not a photo we can read.");
            if ((long)info.Width * info.Height > maxPixels) throw new InvalidPhotoException("The picture is too large.");
            if (codec.FrameCount > 1) throw new InvalidPhotoException("Animated images are not accepted.");

            using var decoded = new SKBitmap(new SKImageInfo(info.Width, info.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
            if (codec.GetPixels(decoded.Info, decoded.GetPixels()) is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
                throw new InvalidPhotoException("That file is not a photo we can read.");

            using var upright = TurnUpright(decoded, codec.EncodedOrigin);
            using var sized = Math.Max(upright.Width, upright.Height) > MaxSide ? ShrinkTo(upright, MaxSide) : null;
            var final = sized ?? upright;

            // Skia writes no EXIF/XMP/ICC unless asked, so re-encoding is what removes the phone's metadata.
            using var image = SKImage.FromBitmap(final);
            using var encoded = image.Encode(SKEncodedImageFormat.Jpeg, 82)
                                ?? throw new InvalidPhotoException("That file is not a photo we can read.");
            var jpeg = encoded.ToArray();

            return new ProcessedPhoto(
                jpeg,
                Convert.ToHexString(SHA256.HashData(jpeg)).ToLowerInvariant(),
                PerceptualHash.Compute(final),
                final.Width,
                final.Height);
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

    /// <summary>
    /// Applies the camera's EXIF orientation (phones often store a sideways picture plus a note saying "rotate me"), and
    /// flattens any transparency onto white because JPEG cannot hold it.
    /// </summary>
    private static SKBitmap TurnUpright(SKBitmap source, SKEncodedOrigin origin)
    {
        float w = source.Width, h = source.Height;
        // Maps a source point (x, y) to its place in the upright picture: x' = sx*x + kx*y + tx, y' = ky*x + sy*y + ty.
        (SKMatrix Matrix, bool Swap) = origin switch
        {
            SKEncodedOrigin.TopRight => (new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1), false),     // mirrored
            SKEncodedOrigin.BottomRight => (new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1), false), // upside down
            SKEncodedOrigin.BottomLeft => (new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1), false),   // flipped vertically
            SKEncodedOrigin.LeftTop => (new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1), true),        // transposed
            SKEncodedOrigin.RightTop => (new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1), true),      // turn 90 degrees clockwise
            SKEncodedOrigin.RightBottom => (new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1), true),  // transverse
            SKEncodedOrigin.LeftBottom => (new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1), true),    // turn 90 degrees counter-clockwise
            _ => (SKMatrix.Identity, false),
        };

        var width = Swap ? source.Height : source.Width;
        var height = Swap ? source.Width : source.Height;
        var result = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque));
        using var canvas = new SKCanvas(result);
        canvas.Clear(SKColors.White);
        canvas.SetMatrix(Matrix);
        canvas.DrawBitmap(source, 0, 0);
        return result;
    }

    private static SKBitmap ShrinkTo(SKBitmap source, int maxSide)
    {
        var scale = (double)maxSide / Math.Max(source.Width, source.Height);
        var width = Math.Max(1, (int)Math.Round(source.Width * scale));
        var height = Math.Max(1, (int)Math.Round(source.Height * scale));
        return source.Resize(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque), Smooth)
               ?? throw new InvalidPhotoException("That file is not a photo we can read.");
    }
}

/// <summary>A 64-bit "difference hash": similar pictures (resized, recompressed) give hashes a few bits apart.</summary>
public static class PerceptualHash
{
    private static readonly SKSamplingOptions Smooth = new(SKCubicResampler.Mitchell);

    public static long Compute(SKBitmap source)
    {
        using var small = source.Resize(new SKImageInfo(9, 8, SKColorType.Rgba8888, SKAlphaType.Opaque), Smooth)
                          ?? throw new InvalidOperationException("Could not shrink the picture for fingerprinting.");
        ulong hash = 0;
        var bit = 0;
        for (var y = 0; y < 8; y++)
            for (var x = 0; x < 8; x++)
            {
                if (Luma(small.GetPixel(x, y)) > Luma(small.GetPixel(x + 1, y))) hash |= 1UL << bit;
                bit++;
            }
        return unchecked((long)hash);
    }

    private static int Luma(SKColor p) => (p.Red * 299 + p.Green * 587 + p.Blue * 114) / 1000;

    /// <summary>How many of the 64 bits differ (0 = identical picture).</summary>
    public static int Distance(long a, long b) => BitOperations.PopCount(unchecked((ulong)(a ^ b)));
}
