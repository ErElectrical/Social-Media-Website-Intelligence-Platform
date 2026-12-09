
using HtmlAgilityPack;
using SocialWebIntelligence.Infrastructure.Collectors.WebSites;

namespace SocialWebIntelligence.Infrastructure.Collectors.Websites;

/// <summary>
/// Discovers individual news article URLs from a News listing page.
/// Uses the existing website content provider so HTTP/Playwright
/// fallback behavior remains centralized.
/// </summary>
public class NewsArticleDiscoveryService
{
    private readonly IWebsiteContentProvider _contentProvider;

    public NewsArticleDiscoveryService(
        IWebsiteContentProvider contentProvider)
    {
        _contentProvider = contentProvider;
    }

    public async Task<List<string>> DiscoverAsync(
        string listingPageUrl,
        CancellationToken cancellationToken = default)
    {
        // Validate the listing URL before making a request.
        if (!Uri.TryCreate(
                listingPageUrl,
                UriKind.Absolute,
                out var listingUri) ||
            (listingUri.Scheme != Uri.UriSchemeHttp &&
             listingUri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException(
                "A valid HTTP or HTTPS News listing URL is required.",
                nameof(listingPageUrl));
        }

        // Download the listing page using the existing content provider.
        var pageContent = await _contentProvider.GetPageAsync(
            listingUri.AbsoluteUri,
            cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();

        if (pageContent.StatusCode < 200 ||
            pageContent.StatusCode >= 300)
        {
            throw new HttpRequestException(
                $"News listing request failed. " +
                $"URL: {pageContent.FinalUrl} | " +
                $"Status: {pageContent.StatusCode}");
        }

        var document = new HtmlDocument();
        document.LoadHtml(pageContent.Html);

        // Use the final URL because the website may redirect the request.
        var baseUri = new Uri(pageContent.FinalUrl);

        // Find all links. Candidate filtering happens below.
        var anchorNodes = document.DocumentNode.SelectNodes("//a[@href]");

        if (anchorNodes == null)
            return new List<string>();

        var articleUrls = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase);

        foreach (var anchor in anchorNodes)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string href = HtmlEntity.DeEntitize(
                anchor.GetAttributeValue("href", string.Empty)).Trim();

            if (string.IsNullOrWhiteSpace(href))
                continue;

            // Ignore non-navigation links.
            if (href.StartsWith("#") ||
                href.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) ||
                href.StartsWith("tel:", StringComparison.OrdinalIgnoreCase) ||
                href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            // Resolve relative URLs against the actual listing page URL.
            if (!Uri.TryCreate(baseUri, href, out var articleUri))
                continue;

            if (articleUri.Scheme != Uri.UriSchemeHttp &&
                articleUri.Scheme != Uri.UriSchemeHttps)
            {
                continue;
            }

            // Do not collect articles hosted on external websites.
            if (!string.Equals(
                    articleUri.Host,
                    baseUri.Host,
                    StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            // Remove fragments to avoid treating the same article
            // with different #section values as separate articles.
            var builder = new UriBuilder(articleUri)
            {
                Fragment = string.Empty
            };

            string normalizedUrl = builder.Uri.AbsoluteUri;

            // Ignore files, navigation pages and common non-article URLs.
            if (IsExcludedUrl(builder.Uri))
                continue;

            // Only accept links that look like article links.
            if (!LooksLikeArticleLink(
                    anchor,
                    builder.Uri,
                    baseUri))
            {
                continue;
            }

            articleUrls.Add(normalizedUrl);
        }

        return articleUrls.ToList();
    }

    /// <summary>
    /// Filters common non-article destinations.
    /// This is a heuristic, not a universal website classification rule.
    /// </summary>
    private static bool IsExcludedUrl(Uri uri)
    {
        string path = uri.AbsolutePath.ToLowerInvariant();

        string[] excludedExtensions =
        {
            ".pdf", ".jpg", ".jpeg", ".png", ".gif",
            ".webp", ".svg", ".css", ".js", ".xml",
            ".zip", ".doc", ".docx", ".xls", ".xlsx"
        };

        if (excludedExtensions.Any(path.EndsWith))
            return true;

        string[] excludedSegments =
        {
            "/login", "/signin", "/register", "/account",
            "/search", "/tag/", "/category/", "/author/",
            "/page/", "/feed", "/rss", "/privacy",
            "/terms", "/contact", "/about"
        };

        return excludedSegments.Any(segment =>
            path.Contains(segment, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Accepts links that are either:
    /// 1. Nested below the News listing URL, or
    /// 2. Located inside a recognizable article/news/post card.
    /// </summary>
    private static bool LooksLikeArticleLink(
        HtmlNode anchor,
        Uri articleUri,
        Uri listingUri)
    {
        string listingPath = listingUri.AbsolutePath.TrimEnd('/');
        string articlePath = articleUri.AbsolutePath.TrimEnd('/');

        // Example:
        // Listing: /news
        // Article: /news/new-product-launch
        if (!string.IsNullOrEmpty(listingPath) &&
            articlePath.StartsWith(
                listingPath + "/",
                StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // Look for recognizable article/card containers.
        var parent = anchor.ParentNode;

        while (parent != null)
        {
            string classAndId =
                parent.GetAttributeValue("class", string.Empty) + " " +
                parent.GetAttributeValue("id", string.Empty);

            classAndId = classAndId.ToLowerInvariant();

            if (parent.Name.Equals("article",
                    StringComparison.OrdinalIgnoreCase) ||
                classAndId.Contains("article") ||
                classAndId.Contains("news") ||
                classAndId.Contains("post") ||
                classAndId.Contains("story"))
            {
                return true;
            }

            // Avoid scanning the entire document for a matching container.
            if (parent.Name.Equals("body",
                    StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            parent = parent.ParentNode;
        }

        return false;
    }
}
