
using HtmlAgilityPack;
using SocialWebIntelligence.Core.DTOs;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SocialWebIntelligence.Infrastructure.Collectors.SocialMedia.YouTube;

/// <summary>
/// Discovers publicly visible videos and Shorts from a YouTube channel.
///
/// RESPONSIBILITIES:
/// - Inspect the channel's Videos and Shorts tabs.
/// - Extract video metadata from rendered HTML.
/// - Remove duplicate video IDs.
/// - Return the latest available video records.
///
/// /// NOTE:
/// The browser provider handles page navigation and incremental scrolling.
/// This service handles video-card identification and metadata extraction.
/// Publication dates obtained from relative labels are estimates.
/// </summary>
public sealed class YouTubeVideoDiscoveryService
{
    private readonly YouTubeCdpBrowserProvider _browserProvider;

    public YouTubeVideoDiscoveryService(
        YouTubeCdpBrowserProvider browserProvider)
    {
        _browserProvider = browserProvider;
    }

    /// <summary>
    /// Discovers up to 25 regular videos and 25 Shorts from a channel.
    ///
    /// Each content type is collected independently so that a channel
    /// with many regular videos cannot exclude its Shorts from the results.
    /// </summary>
    public async Task<List<YouTubeVideoDTO>> DiscoverLatestVideosAsync(
        string cdpEndpoint,
        string channelUrl,
        int maxVideosPerType = 25,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(channelUrl))
        {
            throw new ArgumentException(
                "Channel URL is required.",
                nameof(channelUrl));
        }

        if (maxVideosPerType < 1 || maxVideosPerType > 25)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxVideosPerType),
                "Maximum videos per type must be between 1 and 25.");
        }

        var normalizedChannelUrl = NormalizeChannelUrl(channelUrl);

        // Collect regular videos and Shorts independently.
        // Each task has its own limit and content-type identification.
        var regularVideosTask = CollectVideosFromPageAsync(
            cdpEndpoint,
            $"{normalizedChannelUrl}/videos",
            false,
            cancellationToken);

        var shortsTask = CollectVideosFromPageAsync(
            cdpEndpoint,
            $"{normalizedChannelUrl}/shorts",
            true,
            cancellationToken);

        await Task.WhenAll(regularVideosTask, shortsTask);

        cancellationToken.ThrowIfCancellationRequested();

        // Keep the latest available records from each category separately.
        var regularVideos = regularVideosTask.Result
            .Where(x => !string.IsNullOrWhiteSpace(x.VideoId))
            .GroupBy(x => x.VideoId)
            .Select(group => group.First())
            .OrderByDescending(x => x.PublishedAt ?? DateTime.MinValue)
            .Take(maxVideosPerType)
            .ToList();

        var shorts = shortsTask.Result
            .Where(x => !string.IsNullOrWhiteSpace(x.VideoId))
            .GroupBy(x => x.VideoId)
            .Select(group => group.First())
            .OrderByDescending(x => x.PublishedAt ?? DateTime.MinValue)
            .Take(maxVideosPerType)
            .ToList();

        // Combine the two independent collections.
        // Do not apply another global Take(), because that would
        // reintroduce the original category imbalance.
        return regularVideos
            .Concat(shorts)
            .ToList();
    }

    /// <summary>
    /// Opens a channel tab and extracts its currently rendered video cards.
    /// </summary>
    private async Task<List<YouTubeVideoDTO>> CollectVideosFromPageAsync(
        string cdpEndpoint,
        string pageUrl,
        bool isShortsTab,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        //var pageResult = await _browserProvider.InspectPageAsync(
        //    cdpEndpoint,
        //    pageUrl,
        //    cancellationToken);

        // Use the video-specific browser inspection method so YouTube
        // can load additional video cards through incremental scrolling.
        var pageResult = await _browserProvider.InspectPageWithScrollingAsync(
            cdpEndpoint,
            pageUrl,
            maxScrolls: 15,
            scrollDelayMs: 1500,
            cancellationToken: cancellationToken);

        var document = new HtmlDocument();
        document.LoadHtml(pageResult.Html);

        // Check whether YouTube returned video data in its HTML or initial JSON.
        var html = pageResult.Html;


        // Inspect the structured YouTube data to identify the actual
        // renderer types used by the current channel page.
        var initialDataJson = ExtractInitialDataJson(pageResult.Html);

        if (!string.IsNullOrWhiteSpace(initialDataJson))
        {
            using var jsonDocument = JsonDocument.Parse(initialDataJson);

            var rendererCounts = new Dictionary<string, int>();

            void InspectJson(JsonElement element)
            {
                if (element.ValueKind == JsonValueKind.Object)
                {
                    foreach (var property in element.EnumerateObject())
                    {
                        if (property.Name.EndsWith(
                            "Renderer",
                            StringComparison.Ordinal))
                        {
                            rendererCounts.TryGetValue(
                                property.Name,
                                out var count);

                            rendererCounts[property.Name] = count + 1;
                        }

                        InspectJson(property.Value);
                    }
                }
                else if (element.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in element.EnumerateArray())
                        InspectJson(item);
                }
            }

            InspectJson(jsonDocument.RootElement);

            foreach (var renderer in rendererCounts.OrderByDescending(x => x.Value))
            {
                System.Diagnostics.Debug.WriteLine(
                    $"{renderer.Key}: {renderer.Value}");
            }
        }
        else
        {
            System.Diagnostics.Debug.WriteLine(
                "ytInitialData JSON could not be extracted.");
        }

        var searchTerms = new[]
        {
            "ytInitialData",
            "ytd-rich-grid-media",
            "ytd-grid-video-renderer",
            "ytd-video-renderer",
            "ytd-reel-item-renderer",
            "videoRenderer",
            "gridVideoRenderer",
            "reelItemRenderer",
            "richGridRenderer",
            "watch?v=",
            "/shorts/",
            "Sign in",
            "Before you continue"
        };

        foreach (var term in searchTerms)
        {
            var count = Regex.Matches(
                html,
                Regex.Escape(term),
                RegexOptions.IgnoreCase).Count;

            System.Diagnostics.Debug.WriteLine(
                $"{term}: {count}");
        }

        System.Diagnostics.Debug.WriteLine(
    $"Final URL: {pageResult.FinalUrl}");

        System.Diagnostics.Debug.WriteLine(
            $"HTTP Status: {pageResult.StatusCode}");

        System.Diagnostics.Debug.WriteLine(
            $"HTML Length: {html.Length}");

        // YouTube uses different renderer elements for regular videos
        // and Shorts. These selectors cover common channel-page layouts.
        //var cards = document.DocumentNode.SelectNodes(
        //    "//ytd-rich-grid-media" +
        //    " | //ytd-grid-video-renderer" +
        //    " | //ytd-video-renderer" +
        //    " | //ytd-reel-item-renderer");

        var cards = isShortsTab
            ? document.DocumentNode.SelectNodes(
                "//ytd-rich-item-renderer[.//ytm-shorts-lockup-view-model]")
            : document.DocumentNode.SelectNodes(
                "//ytd-rich-item-renderer[.//yt-lockup-view-model]");


        // Count the actual new YouTube card structures before attempting extraction.
        // Count the regular video card structures used by YouTube's current layout.
        System.Diagnostics.Debug.WriteLine(
            "Regular lockup cards: {0}",
            document.DocumentNode.SelectNodes(
                "//yt-lockup-view-model")?.Count ?? 0);

        // Count the Shorts card structures separately because YouTube uses a different layout.
        System.Diagnostics.Debug.WriteLine(
            "Shorts lockup cards: {0}",
            document.DocumentNode.SelectNodes(
                "//ytm-shorts-lockup-view-model")?.Count ?? 0);

        var videos = new List<YouTubeVideoDTO>();

        if (cards == null)
        {
            System.Diagnostics.Debug.WriteLine(
                $"No video cards found. Shorts tab: {isShortsTab}");

            return videos;
        }

        System.Diagnostics.Debug.WriteLine(
            $"Video cards found: {cards.Count}. Shorts tab: {isShortsTab}");

        foreach (var card in cards)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var video = ExtractVideo(card, isShortsTab);

            if (video != null)
            {
                videos.Add(video);
            }
        }

        return videos;
    }



    /// <summary>
    /// Extracts the ytInitialData JSON object from YouTube's HTML.
    /// Brace tracking is used because the JSON contains nested objects.
    /// Braces inside quoted strings are ignored.
    /// </summary>
    private static string? ExtractInitialDataJson(string html)
    {
        const string marker = "ytInitialData";

        var markerIndex = html.IndexOf(
            marker,
            StringComparison.Ordinal);

        if (markerIndex < 0)
            return null;

        var startIndex = html.IndexOf('{', markerIndex);

        if (startIndex < 0)
            return null;

        var depth = 0;
        var insideString = false;
        var escaped = false;

        for (var i = startIndex; i < html.Length; i++)
        {
            var current = html[i];

            if (insideString)
            {
                if (escaped)
                {
                    escaped = false;
                    continue;
                }

                if (current == '\\')
                {
                    escaped = true;
                    continue;
                }

                if (current == '"')
                    insideString = false;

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
                    return html[startIndex..(i + 1)];
            }
        }

        return null;
    }



    /// <summary>
    /// Extracts metadata from one YouTube video card.
    ///
    /// Regular videos and Shorts use different HTML structures.
    /// Keeping their field extraction separate prevents assumptions
    /// about one card type from breaking the other.
    /// </summary>
    private static YouTubeVideoDTO? ExtractVideo(
        HtmlNode card,
        bool isShortsTab)
    {
        string? href;
        string? title;
        string? thumbnailUrl;
        string? viewsText = null;
        string? publishedText = null;
        string? durationText = null;

        if (isShortsTab)
        {
            // Shorts use a dedicated lockup element and a different title link.
            var videoLink = card.SelectSingleNode(
                ".//a[contains(@class, 'shortsLockupViewModelHostOutsideMetadataEndpoint')]");

            href = videoLink?.GetAttributeValue("href", null);
            title = videoLink?.GetAttributeValue("title", null);

            var thumbnailNode = card.SelectSingleNode(
                ".//yt-thumbnail-view-model//img");

            thumbnailUrl = thumbnailNode?.GetAttributeValue("src", null);

            var viewsNode = card.SelectSingleNode(
                ".//*[contains(@class, 'shortsLockupViewModelHostMetadataSubheadPartText')]");

            viewsText = viewsNode?.InnerText;

            // The supplied Shorts markup does not expose publication dates
            // or durations, so these fields intentionally remain null.
        }
        else
        {
            // Regular videos use the yt-lockup-view-model structure.
            //var videoLink = card.SelectSingleNode(
            //    ".//a[contains(@class, 'ytLockupMetadataViewModelTitle')]");

            // Prefer YouTube's known title link, but fall back to a watch URL.
            // This avoids depending entirely on a CSS class that YouTube can change.
            var videoLink = card.SelectSingleNode(
                ".//a[contains(@class, 'ytLockupMetadataViewModelTitle')]")
                ?? card.SelectSingleNode(
                    ".//a[contains(@href, '/watch?v=')]");

            href = videoLink?.GetAttributeValue("href", null);
            //title = videoLink?.GetAttributeValue("title", null);

            // Some YouTube layouts expose the title on the link, while others
            // expose it on the nested heading.
            title = videoLink?.GetAttributeValue("title", null);

            if (string.IsNullOrWhiteSpace(title))
            {
                title = card.SelectSingleNode(".//h3")
                    ?.GetAttributeValue("title", null);
            }

            if (string.IsNullOrWhiteSpace(title))
            {
                title = videoLink?.InnerText;
            }

            var thumbnailNode = card.SelectSingleNode(
                ".//yt-thumbnail-view-model//img");

            thumbnailUrl = thumbnailNode?.GetAttributeValue("src", null);

            // YouTube exposes views and relative publication dates through
            // accessibility labels in the regular video metadata.
            var metadataNodes = card.SelectNodes(".//span[@aria-label]");

            if (metadataNodes != null)
            {
                foreach (var node in metadataNodes)
                {
                    var label = node.GetAttributeValue("aria-label", "");

                    if (label.Contains("view", StringComparison.OrdinalIgnoreCase))
                        viewsText = label;

                    if (label.Contains("ago", StringComparison.OrdinalIgnoreCase))
                        publishedText = label;
                }
            }

            // The duration badge has a visible time value such as 8:01.
            var durationNode = card.SelectSingleNode(
                ".//badge-shape[@aria-label]");

            durationText = durationNode?.InnerText;
        }

        var videoId = ExtractVideoId(href ?? string.Empty);

        if (string.IsNullOrWhiteSpace(videoId))
            return null;

        title = CleanText(title);

        if (string.IsNullOrWhiteSpace(title))
            return null;

        thumbnailUrl = string.IsNullOrWhiteSpace(thumbnailUrl) ||
                       thumbnailUrl.StartsWith(
                           "data:",
                           StringComparison.OrdinalIgnoreCase)
            ? null
            : thumbnailUrl;

        return new YouTubeVideoDTO
        {
            VideoId = videoId,
            Title = title,
            VideoUrl = isShortsTab
                ? $"https://www.youtube.com/shorts/{videoId}"
                : $"https://www.youtube.com/watch?v={videoId}",
            ThumbnailUrl = thumbnailUrl,
            PublishedAt = ExtractPublishedAt(publishedText ?? string.Empty),
            Duration = ExtractDuration(durationText),
            IsShort = isShortsTab,
            TotalViews = ExtractViewCount(viewsText ?? string.Empty),
            Description = null
        };
    }

    /// <summary>
    /// Extracts the unique 11-character YouTube video ID.
    /// Supports regular watch URLs and Shorts URLs.
    /// </summary>
    private static string? ExtractVideoId(string href)
    {
        if (!Uri.TryCreate(
                href,
                UriKind.RelativeOrAbsolute,
                out var uri))
        {
            return null;
        }

        // Handle relative YouTube links such as /watch?v=VIDEO_ID.
        if (!uri.IsAbsoluteUri)
        {
            uri = new Uri(
                new Uri("https://www.youtube.com"),
                uri);
        }

        var path = uri.AbsolutePath;

        if (path.Equals(
                "/watch",
                StringComparison.OrdinalIgnoreCase))
        {
            var query = System.Web.HttpUtility.ParseQueryString(
                uri.Query);

            var videoId = query["v"];

            return IsValidVideoId(videoId) ? videoId : null;
        }

        if (path.StartsWith(
                "/shorts/",
                StringComparison.OrdinalIgnoreCase))
        {
            var videoId = path["/shorts/".Length..]
                .Split('/')[0];

            return IsValidVideoId(videoId) ? videoId : null;
        }

        return null;
    }

    /// <summary>
    /// YouTube video IDs contain exactly 11 URL-safe characters.
    /// </summary>
    private static bool IsValidVideoId(string? videoId)
    {
        return !string.IsNullOrWhiteSpace(videoId) &&
               Regex.IsMatch(videoId, @"^[A-Za-z0-9_-]{11}$");
    }

    /// <summary>
    /// Extracts the thumbnail URL from a video card.
    /// </summary>
    private static string? ExtractThumbnail(HtmlNode card)
    {
        var image = card.SelectSingleNode(".//img");

        if (image == null)
        {
            return null;
        }

        var thumbnail = image.GetAttributeValue(
            "data-thumb",
            string.Empty);

        if (string.IsNullOrWhiteSpace(thumbnail))
        {
            thumbnail = image.GetAttributeValue(
                "src",
                string.Empty);
        }

        if (string.IsNullOrWhiteSpace(thumbnail) ||
            thumbnail.StartsWith(
                "data:",
                StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return Uri.TryCreate(
            thumbnail,
            UriKind.Absolute,
            out var uri)
                ? uri.ToString()
                : null;
    }

    /// <summary>
    /// Extracts duration from YouTube's thumbnail duration overlay.
    /// </summary>
    /// <summary>
    /// Parses the visible duration badge, for example 8:01 or 1:02:15.
    /// Shorts cards in the inspected markup do not expose a duration.
    /// </summary>
    private static TimeSpan? ExtractDuration(string? durationText)
    {
        durationText = CleanText(durationText);

        if (string.IsNullOrWhiteSpace(durationText))
            return null;

        return TimeSpan.TryParse(
            durationText,
            CultureInfo.InvariantCulture,
            out var duration)
                ? duration
                : null;
    }

    /// <summary>
    /// Converts displayed YouTube view counts into numeric values.
    /// Supports formats such as 34M, 2.7M views and 34 million views.
    /// </summary>
    private static long? ExtractViewCount(string cardText)
    {
        var match = Regex.Match(
            cardText,
            @"([\d,.]+)\s*(K|M|B|thousand|million|billion)?\s*views",
            RegexOptions.IgnoreCase);

        if (!match.Success)
            return null;

        if (!decimal.TryParse(
            match.Groups[1].Value.Replace(",", ""),
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            out var count))
        {
            return null;
        }

        var multiplier = match.Groups[2].Value.ToLowerInvariant() switch
        {
            "k" or "thousand" => 1_000m,
            "m" or "million" => 1_000_000m,
            "b" or "billion" => 1_000_000_000m,
            _ => 1m
        };

        count *= multiplier;

        return count <= long.MaxValue
            ? (long)count
            : null;
    }

    /// <summary>
    /// Extracts YouTube's relative publication date.
    /// The result is an estimate, not an exact publication timestamp.
    /// </summary>
    private static DateTime? ExtractPublishedAt(string cardText)
    {
        var match = Regex.Match(
            cardText,
            @"(\d+)\s+(second|minute|hour|day|week|month|year)s?\s+ago",
            RegexOptions.IgnoreCase);

        if (!match.Success ||
            !int.TryParse(match.Groups[1].Value, out var amount))
        {
            return null;
        }

        var unit = match.Groups[2].Value.ToLowerInvariant();
        var now = DateTime.UtcNow;

        return unit switch
        {
            "second" => now.AddSeconds(-amount),
            "minute" => now.AddMinutes(-amount),
            "hour" => now.AddHours(-amount),
            "day" => now.AddDays(-amount),
            "week" => now.AddDays(-amount * 7),
            "month" => now.AddDays(-amount * 30),
            "year" => now.AddDays(-amount * 365),
            _ => null
        };
    }

    /// <summary>
    /// Removes HTML entities and surrounding whitespace.
    /// </summary>
    private static string CleanText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return HtmlEntity.DeEntitize(value)
            .Replace('\n', ' ')
            .Replace('\r', ' ')
            .Trim();
    }

    /// <summary>
    /// Validates the channel URL and removes an existing tab suffix.
    /// </summary>
    private static string NormalizeChannelUrl(string channelUrl)
    {
        if (!Uri.TryCreate(
                channelUrl,
                UriKind.Absolute,
                out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp &&
             uri.Scheme != Uri.UriSchemeHttps) ||
            !(uri.Host.Equals(
                  "youtube.com",
                  StringComparison.OrdinalIgnoreCase) ||
              uri.Host.EndsWith(
                  ".youtube.com",
                  StringComparison.OrdinalIgnoreCase)))
        {
            throw new ArgumentException(
                "A valid YouTube channel URL is required.",
                nameof(channelUrl));
        }

        var path = uri.AbsolutePath.TrimEnd('/');

        foreach (var suffix in new[]
                 {
                     "/videos",
                     "/shorts",
                     "/featured"
                 })
        {
            if (path.EndsWith(
                    suffix,
                    StringComparison.OrdinalIgnoreCase))
            {
                path = path[..^suffix.Length];
            }
        }

        return $"https://www.youtube.com{path}";
    }
}
