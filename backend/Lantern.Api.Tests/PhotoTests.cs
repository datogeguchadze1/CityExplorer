using Lantern.Api.Services;
using Lantern.Api.Services.Photos;
using SkiaSharp;

namespace Lantern.Api.Tests;

/// <summary>Test pictures: blocky random patterns, so different seeds are clearly different photos.</summary>
public static class TestImages
{
    public static byte[] Jpeg(int seed, int width = 360, int height = 320, bool withGps = false, int? orientation = null)
    {
        var random = new Random(seed);
        var cells = new byte[9, 8];
        for (var x = 0; x < 9; x++)
            for (var y = 0; y < 8; y++)
                cells[x, y] = (byte)random.Next(20, 235);

        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        using (var paint = new SKPaint())
        {
            for (var y = 0; y < 8; y++)
                for (var x = 0; x < 9; x++)
                {
                    paint.Color = new SKColor(cells[x, y], cells[x, y], cells[x, y]);
                    canvas.DrawRect(SKRect.Create(x * width / 9f, y * height / 8f, width / 9f + 1, height / 8f + 1), paint);
                }
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(SKEncodedImageFormat.Jpeg, 90);
        var jpeg = encoded.ToArray();
        return withGps || orientation is not null ? WithExif(jpeg, withGps ? "SecretPhoneMaker" : null, orientation) : jpeg;
    }

    /// <summary>Inserts an EXIF block (the phone's make and/or the "rotate me" orientation note) right after the JPEG start marker.</summary>
    public static byte[] WithExif(byte[] jpeg, string? make, int? orientation)
    {
        var makeBytes = make is null ? [] : System.Text.Encoding.ASCII.GetBytes(make + "\0");
        var entries = (make is null ? 0 : 1) + (orientation is null ? 0 : 1);
        using var tiff = new MemoryStream();
        void U16(int v) { tiff.WriteByte((byte)(v & 0xFF)); tiff.WriteByte((byte)(v >> 8)); }
        void U32(int v) { U16(v & 0xFFFF); U16(v >> 16); }

        tiff.Write("II"u8); U16(42); U32(8);              // little-endian TIFF header, first directory at offset 8
        U16(entries);
        var dataStart = 8 + 2 + entries * 12 + 4;
        if (make is not null) { U16(0x010F); U16(2); U32(makeBytes.Length); U32(dataStart); }   // Make (text, stored after the directory)
        if (orientation is not null) { U16(0x0112); U16(3); U32(1); U16(orientation.Value); U16(0); } // Orientation (one short value)
        U32(0);                                           // no next directory
        tiff.Write(makeBytes);

        var exif = new List<byte>("Exif\0\0"u8.ToArray());
        exif.AddRange(tiff.ToArray());
        var length = exif.Count + 2;
        var result = new List<byte> { 0xFF, 0xD8, 0xFF, 0xE1, (byte)(length >> 8), (byte)(length & 0xFF) };
        result.AddRange(exif);
        result.AddRange(jpeg.Skip(2)); // everything after the original start marker
        return result.ToArray();
    }
}

public class PhotoProcessorTests
{
    [Fact]
    public async Task Large_pictures_are_shrunk_to_1280_on_the_long_side()
    {
        var processed = await PhotoProcessor.ProcessAsync(new MemoryStream(TestImages.Jpeg(1, 3000, 2000)));

        Assert.Equal(1280, processed.Width);
        Assert.InRange(processed.Height, 852, 854);
    }

    [Fact]
    public async Task Small_pictures_are_not_enlarged()
    {
        var processed = await PhotoProcessor.ProcessAsync(new MemoryStream(TestImages.Jpeg(1, 400, 300)));

        Assert.Equal(400, processed.Width);
        Assert.Equal(300, processed.Height);
    }

    [Fact]
    public async Task Metadata_such_as_the_phone_model_and_GPS_is_stripped()
    {
        var original = TestImages.Jpeg(2, withGps: true);
        Assert.Contains("SecretPhoneMaker", System.Text.Encoding.ASCII.GetString(original)); // sanity: the test image really has EXIF

        var processed = await PhotoProcessor.ProcessAsync(new MemoryStream(original));

        Assert.DoesNotContain("SecretPhoneMaker", System.Text.Encoding.ASCII.GetString(processed.Jpeg));
        Assert.DoesNotContain("Exif", System.Text.Encoding.ASCII.GetString(processed.Jpeg));
    }

    [Theory]
    [InlineData(1, 400, 200)]   // as stored
    [InlineData(3, 400, 200)]   // upside down: same size
    [InlineData(6, 200, 400)]   // a phone held upright: stored sideways with a "rotate 90 degrees" note
    [InlineData(8, 200, 400)]
    public async Task The_orientation_note_from_the_camera_is_applied(int orientation, int expectedWidth, int expectedHeight)
    {
        var sideways = TestImages.Jpeg(7, 400, 200, orientation: orientation);

        var processed = await PhotoProcessor.ProcessAsync(new MemoryStream(sideways));

        Assert.Equal(expectedWidth, processed.Width);
        Assert.Equal(expectedHeight, processed.Height);
    }

    [Fact]
    public async Task A_sideways_photo_and_its_upright_version_are_recognised_as_the_same_picture()
    {
        var upright = await PhotoProcessor.ProcessAsync(new MemoryStream(TestImages.Jpeg(21, 400, 200)));
        // Same pixels, but stored the way a phone does it: rotated, with a note.
        using var bitmap = SkiaSharp.SKBitmap.Decode(TestImages.Jpeg(21, 400, 200));
        using var rotated = new SkiaSharp.SKBitmap(200, 400);
        using (var canvas = new SkiaSharp.SKCanvas(rotated))
        {
            canvas.Translate(0, 400);
            canvas.RotateDegrees(-90); // undoes a 90-degree clockwise turn
            canvas.DrawBitmap(bitmap, 0, 0);
        }
        using var image = SkiaSharp.SKImage.FromBitmap(rotated);
        var stored = TestImages.WithExif(image.Encode(SkiaSharp.SKEncodedImageFormat.Jpeg, 90).ToArray(), null, 6);

        var fromPhone = await PhotoProcessor.ProcessAsync(new MemoryStream(stored));

        Assert.Equal((upright.Width, upright.Height), (fromPhone.Width, fromPhone.Height));
        Assert.True(PerceptualHash.Distance(upright.PHash, fromPhone.PHash) <= SubmissionService.SamePictureBits + 4);
    }

    [Fact]
    public async Task A_picture_with_transparency_is_flattened_onto_white()
    {
        using var bitmap = new SkiaSharp.SKBitmap(new SkiaSharp.SKImageInfo(64, 64, SkiaSharp.SKColorType.Rgba8888, SkiaSharp.SKAlphaType.Premul));
        bitmap.Erase(SkiaSharp.SKColors.Transparent);
        using var image = SkiaSharp.SKImage.FromBitmap(bitmap);
        var png = image.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100).ToArray();

        var processed = await PhotoProcessor.ProcessAsync(new MemoryStream(png));

        using var result = SkiaSharp.SKBitmap.Decode(processed.Jpeg);
        var pixel = result.GetPixel(32, 32);
        Assert.True(pixel.Red > 240 && pixel.Green > 240 && pixel.Blue > 240);
    }

    [Fact]
    public async Task The_same_picture_gives_the_same_fingerprint_even_when_resized_and_recompressed()
    {
        var big = await PhotoProcessor.ProcessAsync(new MemoryStream(TestImages.Jpeg(3, 1800, 1600)));
        var small = await PhotoProcessor.ProcessAsync(new MemoryStream(TestImages.Jpeg(3, 450, 400)));

        Assert.True(PerceptualHash.Distance(big.PHash, small.PHash) <= SubmissionService.SamePictureBits);
    }

    [Fact]
    public async Task Different_pictures_have_different_fingerprints()
    {
        var a = await PhotoProcessor.ProcessAsync(new MemoryStream(TestImages.Jpeg(10)));
        var b = await PhotoProcessor.ProcessAsync(new MemoryStream(TestImages.Jpeg(11)));

        Assert.NotEqual(a.Sha256, b.Sha256);
        Assert.True(PerceptualHash.Distance(a.PHash, b.PHash) > SubmissionService.SamePictureBits);
    }

    [Theory]
    [InlineData("")]
    [InlineData("this is not a picture")]
    public async Task Garbage_is_refused(string text)
    {
        await Assert.ThrowsAsync<InvalidPhotoException>(() =>
            PhotoProcessor.ProcessAsync(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text))));
    }

    [Fact]
    public async Task Pictures_with_too_many_pixels_are_refused()
    {
        await Assert.ThrowsAsync<InvalidPhotoException>(() =>
            PhotoProcessor.ProcessAsync(new MemoryStream(TestImages.Jpeg(4, 400, 400)), default, maxPixels: 1000));
    }
}

public class VerdictParserTests
{
    [Fact]
    public void Reads_a_plain_json_answer()
    {
        var verdict = VerdictParser.Parse("""{"approved": true, "confidence": 88, "summary": "Clearly the fountain."}""", "anthropic");

        Assert.True(verdict.Approved);
        Assert.Equal(88, verdict.Confidence);
        Assert.Equal("Clearly the fountain.", verdict.Summary);
        Assert.Equal("anthropic", verdict.VerifiedBy);
    }

    [Fact]
    public void Finds_the_json_inside_extra_text_and_code_fences()
    {
        var verdict = VerdictParser.Parse("Sure!\n```json\n{\"approved\": false, \"confidence\": 20, \"summary\": \"A street.\"}\n```", "x");

        Assert.False(verdict.Approved);
        Assert.Equal(20, verdict.Confidence);
    }

    [Fact]
    public void Clamps_confidence_and_defaults_it_when_missing()
    {
        Assert.Equal(100, VerdictParser.Parse("""{"approved": true, "confidence": 500}""", "x").Confidence);
        Assert.Equal(0, VerdictParser.Parse("""{"approved": true, "confidence": -5}""", "x").Confidence);
        Assert.Equal(50, VerdictParser.Parse("""{"approved": true}""", "x").Confidence);
    }

    [Fact]
    public void Cuts_very_long_summaries()
    {
        var verdict = VerdictParser.Parse($$"""{"approved": true, "confidence": 70, "summary": "{{new string('a', 900)}}"}""", "x");

        Assert.Equal(300, verdict.Summary.Length);
    }

    [Theory]
    [InlineData("no json here")]
    [InlineData("{ broken")]
    [InlineData("""{"confidence": 90}""")]
    [InlineData("""{"approved": "yes"}""")]
    public void Unreadable_answers_count_as_a_failed_check_not_an_approval(string text)
    {
        Assert.Throws<VerifierUnavailableException>(() => VerdictParser.Parse(text, "x"));
    }
}

public class StreakCalculatorTests
{
    private static readonly DateOnly Today = new(2026, 11, 10);

    [Theory]
    [InlineData(0, null, 1)]           // first ever
    [InlineData(3, "2026-11-09", 4)]   // yesterday: chain continues
    [InlineData(3, "2026-11-10", 3)]   // second quest today: unchanged
    [InlineData(5, "2026-11-08", 1)]   // missed a day: start again
    [InlineData(5, "2026-10-01", 1)]
    public void After_a_completion(int streak, string? last, int expected)
    {
        DateOnly? lastDate = last is null ? null : DateOnly.Parse(last);

        Assert.Equal(expected, StreakCalculator.AfterCompletion(streak, lastDate, Today));
    }

    [Theory]
    [InlineData(4, null, 0)]
    [InlineData(4, "2026-11-10", 4)]
    [InlineData(4, "2026-11-09", 4)]   // still alive: today can still extend it
    [InlineData(4, "2026-11-08", 0)]   // broken
    public void What_is_shown_right_now(int streak, string? last, int expected)
    {
        DateOnly? lastDate = last is null ? null : DateOnly.Parse(last);

        Assert.Equal(expected, StreakCalculator.Effective(streak, lastDate, Today));
    }
}
