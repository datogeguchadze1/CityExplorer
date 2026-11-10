using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Messages;

namespace Lantern.Api.Services.Photos;

/// <summary>
/// Asks Claude whether a proof photo plausibly shows the place the player was sent to and was taken in person.
/// The player's position has already been checked by the server; this only judges the picture.
/// </summary>
public sealed class AnthropicPhotoVerifier : IPhotoVerifier
{
    public const string VerifierName = "anthropic";

    // Everything that never changes lives here (and in the API request's system field), so it can be cached.
    private const string SystemPrompt = """
        You review proof photos for Lantern, a real-world city exploration game in Georgia. A player was sent to a
        specific place and must send a photo taken there, in person, just now. The server has already checked the
        player's phone location; you judge only the photo (and the selfie, if one is attached).

        Approve a photo that plausibly shows the place or its immediate surroundings: the place itself, a sign, plaque,
        statue, building, park, mural or view that fits the description. The place may look different at night or in
        poor light, and OpenStreetMap names can be in Georgian or English, so be fair.

        Reject: screenshots, photos of a screen or a printed picture, stock or professional promotional images,
        obviously AI-generated or heavily edited images, blurry/black/blank images, and scenes that cannot be this
        place (for example an indoor room for a monument). If a selfie is attached, it should show a real person at the
        same place; reject if it clearly does not.

        Answer with ONLY a JSON object, no other text:
        {"approved": true or false, "confidence": integer from 0 to 100, "summary": "one short sentence in English a player can understand"}
        """;

    private readonly AnthropicClient _client;
    private readonly VerificationOptions _options;
    private readonly ILogger<AnthropicPhotoVerifier> _log;

    public AnthropicPhotoVerifier(string apiKey, VerificationOptions options, ILogger<AnthropicPhotoVerifier> log)
    {
        _client = new AnthropicClient { ApiKey = apiKey };
        _options = options;
        _log = log;
    }

    public string Name => VerifierName;

    public async Task<PhotoVerdict> VerifyAsync(PhotoCheck check, CancellationToken ct = default)
    {
        var content = new List<ContentBlockParam>
        {
            new TextBlockParam { Text = Describe(check) },
            Image(check.Photo),
        };
        if (check.Selfie is not null)
        {
            content.Add(new TextBlockParam { Text = "The next image is the selfie the player added." });
            content.Add(Image(check.Selfie));
        }

        Message response;
        try
        {
            response = await _client.Messages.Create(
                new MessageCreateParams
                {
                    Model = _options.Model,
                    MaxTokens = 2048,
                    System = SystemPrompt,
                    OutputConfig = new OutputConfig { Effort = Effort.Low }, // a yes/no judgement, not deep reasoning
                    Messages = [new UserMessageParam { Content = content }],
                },
                ct);
        }
        catch (AnthropicApiException ex)
        {
            _log.LogWarning(ex, "Anthropic request failed");
            throw new VerifierUnavailableException("The photo check is busy. Please try again in a moment.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new VerifierUnavailableException("The photo check could not be reached. Please try again.", ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new VerifierUnavailableException("The photo check took too long. Please try again.", ex);
        }

        if (response.StopReason == "refusal" || response.StopReason == "max_tokens")
        {
            _log.LogWarning("Anthropic photo check stopped early: {Reason}", response.StopReason);
            throw new VerifierUnavailableException("The photo check could not finish. Please try again.");
        }

        var text = string.Concat(response.Content.Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text));
        return VerdictParser.Parse(text, VerifierName);
    }

    private static string Describe(PhotoCheck c) =>
        $"""
         The place the player was sent to:
         - Name (English): {c.TitleEn}
         - Name (Georgian): {c.TitleKa}
         - Type of place: {c.Category}
         - What the player was told to do: {c.HintEn}
         - The player's phone is {c.DistanceMeters:0} m from the place (the allowed radius is {c.RadiusMeters} m); this is already verified.

         The proof photo follows.
         """;

    private static ImageBlockParam Image(byte[] jpeg) => new()
    {
        Source = new Base64ImageSource { Data = Convert.ToBase64String(jpeg), MediaType = MediaType.ImageJpeg },
    };
}
