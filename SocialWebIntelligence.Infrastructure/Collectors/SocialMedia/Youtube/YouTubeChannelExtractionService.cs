using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using SocialWebIntelligence.Core.DTOs;

namespace SocialWebIntelligence.Infrastructure.Collectors.SocialMedia.YouTube;

/// <summary>
/// Extracts structured channel profile information from the HTML returned
/// by the YouTube browser provider.
///
/// RESPONSIBILITIES:
/// - Locate and parse YouTube's embedded ytInitialData JSON.
/// - Identify the main channel's metadata and header.
/// - Extract channel identity, description, images and public statistics.
///
/// DESIGN:
/// This service does not open browser pages or access the database.
/// Keeping HTML parsing independent makes it reusable if we later add
/// another HTML collection method besides CDP + Playwright.
///
/// IMPORTANT:
/// YouTube can change its internal page structure. The parser therefore
/// validates required fields and treats optional fields as nullable.
/// </summary>
public class YouTubeChannelExtractionService
{
    // YouTube embeds the initial page response in a JavaScript variable.
    // We parse the JSON value rather than trying to extract fields with HTML
    // selectors or regular expressions.
    private const string InitialDataVariable = "ytInitialData";

    /// <summary>
    /// Extracts the main channel profile from a captured YouTube page.
    /// </summary>
    /// <param name="html">Complete HTML captured by the browser provider.</param>
    /// <returns>A structured channel profile DTO.</returns>
    /// <exception cref="ArgumentException">
    /// Thrown when the supplied HTML is empty.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// Thrown when YouTube's embedded data or required channel identity
    /// fields cannot be found.
    /// </exception>
    public YouTubeChannelProfileDto Extract(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            throw new ArgumentException(
                "YouTube page HTML cannot be empty.",
                nameof(html));
        }

        using JsonDocument document = ParseInitialData(html);

        JsonElement root = document.RootElement;

        // The channelMetadataRenderer at the root metadata level describes
        // the page's main channel, unlike renderer objects for related channels.
        JsonElement channelMetadata = GetRequiredProperty(
            root,
            "metadata",
            "channelMetadataRenderer");

        // The main channel header contains the currently displayed public
        // subscriber and video counts, along with the profile avatar.
        JsonElement pageHeader = GetRequiredProperty(
            root,
            "header",
            "pageHeaderRenderer",
            "content",
            "pageHeaderViewModel");

        string channelId = GetRequiredString(
            channelMetadata,
            "externalId");

        string channelName = GetRequiredString(
            channelMetadata,
            "title");

        string channelUrl = GetOptionalString(
            channelMetadata,
            "channelUrl")
            ?? $"https://www.youtube.com/channel/{channelId}";

        string? handle = ExtractHandle(channelMetadata);

        string? description = GetOptionalString(
            channelMetadata,
            "description");

        string? profileImageUrl = ExtractProfileImageUrl(
            channelMetadata,
            pageHeader);

        string? bannerImageUrl = ExtractBannerImageUrl(pageHeader);

        // Counts are taken from the main page header's accessibility label.
        // This avoids accidentally reading statistics from recommended channels.
        string? statisticsLabel = ExtractMainChannelStatisticsLabel(
            pageHeader);

        (long? subscriberCount, string? subscriberDisplay,
         long? videoCount, string? videoDisplay) =
            ParseStatistics(statisticsLabel);

        return new YouTubeChannelProfileDto
        {
            ChannelId = channelId,
            ChannelName = channelName,
            Handle = handle,
            ChannelUrl = channelUrl,
            Description = description,
            ProfileImageUrl = profileImageUrl,
            BannerImageUrl = bannerImageUrl,
            SubscriberCount = subscriberCount,
            SubscriberCountDisplay = subscriberDisplay,
            VideoCount = videoCount,
            VideoCountDisplay = videoDisplay
        };
    }

    /// <summary>
    /// Finds and parses the JSON assigned to YouTube's ytInitialData variable.
    ///
    /// A brace-aware scan is used because the JSON contains nested objects
    /// and strings that may themselves contain brace characters. A simple
    /// regular expression cannot safely identify the JSON's closing brace.
    /// </summary>
    private static JsonDocument ParseInitialData(string html)
    {
        Match match = Regex.Match(
            html,
            $@"\bvar\s+{InitialDataVariable}\s*=\s*",
            RegexOptions.CultureInvariant);

        if (!match.Success)
        {
            throw new InvalidOperationException(
                "YouTube initial page data was not found in the HTML.");
        }

        int jsonStart = match.Index + match.Length;

        // Skip whitespace between the assignment operator and JSON.
        while (jsonStart < html.Length &&
               char.IsWhiteSpace(html[jsonStart]))
        {
            jsonStart++;
        }

        if (jsonStart >= html.Length || html[jsonStart] != '{')
        {
            throw new InvalidOperationException(
                "YouTube initial page data is not a valid JSON object.");
        }

        int jsonEnd = FindJsonObjectEnd(html, jsonStart);

        if (jsonEnd < 0)
        {
            throw new InvalidOperationException(
                "YouTube initial page JSON is incomplete.");
        }

        string json = html.Substring(
            jsonStart,
            jsonEnd - jsonStart + 1);

        try
        {
            return JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(
                "YouTube initial page JSON could not be parsed.",
                ex);
        }
    }

    /// <summary>
    /// Finds the closing brace for a JSON object while respecting quoted
    /// strings and escaped quotation marks.
    /// </summary>
    private static int FindJsonObjectEnd(string html, int startIndex)
    {
        int depth = 0;
        bool insideString = false;
        bool escaped = false;

        for (int i = startIndex; i < html.Length; i++)
        {
            char current = html[i];

            if (insideString)
            {
                if (escaped)
                {
                    escaped = false;
                }
                else if (current == '\\')
                {
                    escaped = true;
                }
                else if (current == '"')
                {
                    insideString = false;
                }

                continue;
            }

            if (current == '"')
            {
                insideString = true;
            }
            else if (current == '{')
            {
                depth++;
            }
            else if (current == '}')
            {
                depth--;

                if (depth == 0)
                    return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// Reads a required nested JSON property.
    /// Missing properties indicate that the expected YouTube page structure
    /// was not present, so extraction should fail instead of saving bad data.
    /// </summary>
    private static JsonElement GetRequiredProperty(
        JsonElement element,
        params string[] propertyPath)
    {
        foreach (string propertyName in propertyPath)
        {
            if (element.ValueKind != JsonValueKind.Object ||
                !element.TryGetProperty(propertyName, out element))
            {
                throw new InvalidOperationException(
                    $"Required YouTube data property '{propertyName}' was not found.");
            }
        }

        return element;
    }

    /// <summary>
    /// Reads a required non-empty string property.
    /// </summary>
    private static string GetRequiredString(
        JsonElement element,
        string propertyName)
    {
        string? value = GetOptionalString(element, propertyName);

        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException(
                $"Required YouTube channel field '{propertyName}' is empty.");
        }

        return value.Trim();
    }

    /// <summary>
    /// Reads an optional string property without failing the entire
    /// extraction when YouTube omits that field.
    /// </summary>
    private static string? GetOptionalString(
        JsonElement element,
        string propertyName)
    {
        if (element.ValueKind != JsonValueKind.Object ||
            !element.TryGetProperty(propertyName, out JsonElement value) ||
            value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return value.GetString();
    }

    /// <summary>
    /// Extracts the channel handle from YouTube's vanity URL or owner URL.
    /// </summary>
    private static string? ExtractHandle(JsonElement metadata)
    {
        string? vanityUrl = GetOptionalString(
            metadata,
            "vanityChannelUrl");

        if (string.IsNullOrWhiteSpace(vanityUrl) &&
                metadata.TryGetProperty("ownerUrls", out JsonElement ownerUrls) &&
                ownerUrls.ValueKind == JsonValueKind.Array)
        {
            JsonElement firstOwnerUrl = ownerUrls
                .EnumerateArray()
                .FirstOrDefault(x => x.ValueKind == JsonValueKind.String);

            if (firstOwnerUrl.ValueKind == JsonValueKind.String)
                vanityUrl = firstOwnerUrl.GetString();
        }

        if (!Uri.TryCreate(
                vanityUrl,
                UriKind.Absolute,
                out Uri? uri))
        {
            return null;
        }

        string lastSegment = uri.AbsolutePath
            .TrimEnd('/')
            .Split('/')
            .LastOrDefault() ?? string.Empty;

        return lastSegment.StartsWith('@')
            ? lastSegment
            : null;
    }

    /// <summary>
    /// Selects the highest-resolution profile image available.
    /// The metadata avatar is preferred because it contains the channel's
    /// original image variants rather than a potentially smaller UI image.
    /// </summary>
    private static string? ExtractProfileImageUrl(
        JsonElement metadata,
        JsonElement pageHeader)
    {
        if (metadata.TryGetProperty("avatar", out JsonElement avatar) &&
            avatar.TryGetProperty("thumbnails", out JsonElement thumbnails))
        {
            string? url = GetHighestResolutionImageUrl(thumbnails);

            if (!string.IsNullOrWhiteSpace(url))
                return url;
        }

        // Fallback to the image sources displayed in the main channel header.
        JsonElement headerSources = GetRequiredProperty(
            pageHeader,
            "image",
            "decoratedAvatarViewModel",
            "avatar",
            "avatarViewModel",
            "image",
            "sources");

        return GetHighestResolutionImageUrl(headerSources);
    }

    /// <summary>
    /// Returns the URL with the greatest declared width from an image array.
    /// </summary>
    private static string? GetHighestResolutionImageUrl(
        JsonElement imageSources)
    {
        if (imageSources.ValueKind != JsonValueKind.Array)
            return null;

        string? selectedUrl = null;
        int selectedWidth = -1;

        foreach (JsonElement image in imageSources.EnumerateArray())
        {
            string? url = GetOptionalString(image, "url");

            if (string.IsNullOrWhiteSpace(url))
                continue;

            int width = image.TryGetProperty(
                "width",
                out JsonElement widthElement) &&
                widthElement.TryGetInt32(out int parsedWidth)
                    ? parsedWidth
                    : 0;

            if (width > selectedWidth)
            {
                selectedWidth = width;
                selectedUrl = url;
            }
        }

        return selectedUrl;
    }

    /// <summary>
    /// Extracts a banner image from the main channel header when YouTube
    /// supplies an imageBannerViewModel.
    ///
    /// Some channel pages do not expose a banner in the captured response.
    /// In that case the result remains null; no local or unrelated image
    /// is substituted.
    /// </summary>
    private static string? ExtractBannerImageUrl(JsonElement pageHeader)
    {
        if (!TryFindProperty(
                pageHeader,
                "imageBannerViewModel",
                out JsonElement banner))
        {
            return null;
        }

        if (!TryFindProperty(banner, "sources", out JsonElement sources))
            return null;

        return GetHighestResolutionImageUrl(sources);
    }

    /// <summary>
    /// Recursively searches a JSON object for a property name.
    /// This is used only for optional banner data because YouTube's
    /// banner nesting can vary between page layouts.
    /// </summary>
    private static bool TryFindProperty(
        JsonElement element,
        string propertyName,
        out JsonElement result)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            if (element.TryGetProperty(propertyName, out result))
                return true;

            foreach (JsonProperty property in element.EnumerateObject())
            {
                if (TryFindProperty(
                        property.Value,
                        propertyName,
                        out result))
                {
                    return true;
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in element.EnumerateArray())
            {
                if (TryFindProperty(item, propertyName, out result))
                    return true;
            }
        }

        result = default;
        return false;
    }

    /// <summary>
    /// Reads the accessibility label from the main channel's metadata row.
    /// Example from the supplied HTML:
    /// "23.7 million subscribers, 6.4K videos".
    /// </summary>
    private static string? ExtractMainChannelStatisticsLabel(
        JsonElement pageHeader)
    {
        if (!TryFindProperty(
                pageHeader,
                "metadataRows",
                out JsonElement metadataRows) ||
            metadataRows.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (JsonElement row in metadataRows.EnumerateArray())
        {
            if (!TryFindProperty(
                    row,
                    "accessibilityLabel",
                    out JsonElement label))
            {
                continue;
            }

            if (label.ValueKind == JsonValueKind.String)
                return label.GetString();
        }

        return null;
    }

    /// <summary>
    /// Parses the subscriber and video counts from the main header label.
    ///
    /// The original display strings are retained for the UI. Numeric values
    /// are approximate when YouTube supplies abbreviated values such as
    /// "23.7M" or "6.4K"; they must not be treated as exact platform totals.
    /// </summary>
    private static (
        long? SubscriberCount,
        string? SubscriberDisplay,
        long? VideoCount,
        string? VideoDisplay)
        ParseStatistics(string? label)
    {
        if (string.IsNullOrWhiteSpace(label))
            return (null, null, null, null);

        Match match = Regex.Match(
            label,
            @"(?<subscribers>[\d,.]+\s*(?:million|billion|thousand|[KMB])?)\s+subscribers\s*,\s*(?<videos>[\d,.]+\s*[KMB]?)\s+videos",
            RegexOptions.IgnoreCase |
            RegexOptions.CultureInvariant);

        if (!match.Success)
            return (null, null, null, null);

        string subscriberDisplay =
            match.Groups["subscribers"].Value.Trim();

        string videoDisplay =
            match.Groups["videos"].Value.Trim();

        return (
            ParseAbbreviatedCount(subscriberDisplay),
            subscriberDisplay,
            ParseAbbreviatedCount(videoDisplay),
            videoDisplay);
    }

    /// <summary>
    /// Converts abbreviated public counts into approximate numeric values.
    /// For example, "23.7 million" becomes approximately 23,700,000.
    ///
    /// This method deliberately returns null for unrecognized formats
    /// rather than silently interpreting an unknown suffix incorrectly.
    /// </summary>
    private static long? ParseAbbreviatedCount(string value)
    {
        Match match = Regex.Match(
            value.Trim(),
            @"^(?<number>[\d,.]+)\s*(?<suffix>million|billion|thousand|[KMB])?$",
            RegexOptions.IgnoreCase |
            RegexOptions.CultureInvariant);

        if (!match.Success)
            return null;

        string numberText = match.Groups["number"].Value;

        if (!decimal.TryParse(
                numberText,
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out decimal number))
        {
            return null;
        }

        string suffix = match.Groups["suffix"].Value
            .Trim()
            .ToUpperInvariant();

        decimal multiplier = suffix switch
        {
            "K" or "THOUSAND" => 1_000m,
            "M" or "MILLION" => 1_000_000m,
            "B" or "BILLION" => 1_000_000_000m,
            "" => 1m,
            _ => 0m
        };

        if (multiplier == 0m)
            return null;

        decimal result = number * multiplier;

        if (result > long.MaxValue)
            return null;

        return (long)Math.Round(
            result,
            MidpointRounding.AwayFromZero);
    }
}