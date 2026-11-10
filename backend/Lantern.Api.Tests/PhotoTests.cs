using Lantern.Api.Services;
using Lantern.Api.Services.Photos;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Metadata.Profiles.Exif;
using SixLabors.ImageSharp.PixelFormats;

namespace Lantern.Api.Tests;

/// <summary>Test pictures: blocky random patterns, so different seeds are clearly different photos.</summary>
public static class TestImages
{
    public static byte[] Jpeg(int seed, int width = 360, int height = 320, bool withGps = false)
    {
        var random = new Random(seed);
        var cells = new byte[9, 8];
        for (var x = 0; x < 9; x++)
            for (var y = 0; y < 8; y++)
                cells[x, y] = (byte)random.Next(20, 235);

        using var image = new Image<Rgb24>(width, height);
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var v = cells[x * 9 / width, y * 8 / height];
                image[x, y] = new Rgb24(v, v, v);
            }

        if (withGps)
        {
            image.Metadata.ExifProfile = new ExifProfile();
            image.Metadata.ExifProfile.SetValue(ExifTag.Make, "SecretPhoneMaker");
            image.Metadata.ExifProfile.SetValue(ExifTag.GPSLatitudeRef, "N");
        }

        using var buffer = new MemoryStream();
        image.Save(buffer, new JpegEncoder { Quality = 90 });
        return buffer.ToArray();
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
        Assert.NotNull(Image.Load(original).Metadata.ExifProfile); // sanity: the test image really has EXIF

        var processed = await PhotoProcessor.ProcessAsync(new MemoryStream(original));

        using var result = Image.Load(processed.Jpeg);
        Assert.True(result.Metadata.ExifProfile is null || result.Metadata.ExifProfile.Values.Count == 0);
        Assert.DoesNotContain("SecretPhoneMaker", System.Text.Encoding.ASCII.GetString(processed.Jpeg));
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
