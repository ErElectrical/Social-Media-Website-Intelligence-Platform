
using HtmlAgilityPack;
using SocialWebIntelligence.Core.DTOs;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SocialWebIntelligence.Infrastructure.Collectors.Websites;

/// <summary>
/// Extracts structured information from news articles.
///
/// Extraction priority:
/// 1. Schema.org JSON-LD
/// 2. Open Graph metadata
/// 3. Standard HTML metadata
/// 4. HTML element fallbacks
/// </summary>
public class NewsInformationExtractor
{
    public NewsInformation Extract(string html, string pageUrl)
    {
        if (string.IsNullOrWhiteSpace(html))
            throw new ArgumentException("HTML content cannot be empty.");

        var document = new HtmlDocument();
        document.LoadHtml(html);

        // Find structured article information, when provided.
        var jsonLdArticle = FindJsonLdArticle(document);

        var result = new NewsInformation();

        // Extract title using multiple possible sources.
        result.Title =
            GetJsonLdString(jsonLdArticle, "headline")
            ?? GetMetaContent(document, "og:title")
            ?? GetMetaContent(document, "twitter:title")
            ?? CleanText(document.DocumentNode.SelectSingleNode("//h1")?.InnerText)
            ?? CleanText(document.DocumentNode.SelectSingleNode("//title")?.InnerText);

        // Extract publication date.
        result.PublishedDate =
            GetJsonLdString(jsonLdArticle, "datePublished")
            ?? GetMetaContent(document, "article:published_time")
            ?? GetMetaContent(document, "datePublished")
            ?? GetMetaContent(document, "pubdate")
            ?? GetTimeAttribute(document);

        // Extract author.
        result.Author =
            GetJsonLdAuthor(jsonLdArticle)
            ?? GetMetaContent(document, "author")
            ?? GetMetaContent(document, "article:author")
            ?? GetMetaContent(document, "byl");

        // Extract article description.
        result.Description =
            GetJsonLdString(jsonLdArticle, "description")
            ?? GetMetaContent(document, "og:description")
            ?? GetMetaContent(document, "description");

        // Extract featured image.
        var imageUrl =
            GetJsonLdImage(jsonLdArticle)
            ?? GetMetaContent(document, "og:image")
            ?? GetMetaContent(document, "twitter:image");

        result.FeaturedImageUrl = ResolveUrl(imageUrl, pageUrl);

        // Extract the main article content.
        result.Content =
            GetJsonLdString(jsonLdArticle, "articleBody")
            ?? ExtractArticleContent(document);

        return result;
    }

    // ---------------------------------------------------------
    // JSON-LD EXTRACTION
    // ---------------------------------------------------------

    /// <summary>
    /// Searches application/ld+json script elements for an Article,
    /// NewsArticle or BlogPosting object.
    /// Also supports JSON-LD arrays and @graph structures.
    /// </summary>
    private static JsonElement? FindJsonLdArticle(HtmlDocument document)
    {
        var scripts = document.DocumentNode.SelectNodes(
            "//script[@type='application/ld+json']");

        if (scripts == null)
            return null;

        foreach (var script in scripts)
        {
            try
            {
                using var jsonDocument = JsonDocument.Parse(script.InnerText);

                var article = FindArticleNode(jsonDocument.RootElement);

                if (article.HasValue)
                    return article.Value.Clone();
            }
            catch (JsonException)
            {
                // Ignore malformed JSON-LD and continue checking other scripts.
            }
        }

        return null;
    }

    /// <summary>
    /// Recursively searches JSON-LD objects and arrays.
    /// </summary>
    private static JsonElement? FindArticleNode(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                var result = FindArticleNode(item);

                if (result.HasValue)
                    return result;
            }
        }

        if (element.ValueKind != JsonValueKind.Object)
            return null;

        // Check whether this object represents an article.
        if (element.TryGetProperty("@type", out var type))
        {
            var types = new List<string>();

            if (type.ValueKind == JsonValueKind.String)
                types.Add(type.GetString() ?? "");

            else if (type.ValueKind == JsonValueKind.Array)
            {
                types.AddRange(type.EnumerateArray()
                    .Where(x => x.ValueKind == JsonValueKind.String)
                    .Select(x => x.GetString() ?? ""));
            }

            bool isArticle = types.Any(x =>
                x.Contains("Article", StringComparison.OrdinalIgnoreCase) ||
                x.Contains("BlogPosting", StringComparison.OrdinalIgnoreCase));

            if (isArticle)
                return element;
        }

        // Search nested properties, including @graph.
        foreach (var property in element.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.Object ||
                property.Value.ValueKind == JsonValueKind.Array)
            {
                var result = FindArticleNode(property.Value);

                if (result.HasValue)
                    return result;
            }
        }

        return null;
    }

    private static string? GetJsonLdString(
        JsonElement? article,
        string propertyName)
    {
        if (!article.HasValue ||
            !article.Value.TryGetProperty(propertyName, out var value))
            return null;

        if (value.ValueKind == JsonValueKind.String)
            return CleanText(value.GetString());

        return null;
    }

    /// <summary>
    /// Author can be represented as a string, an object with a name,
    /// or an array of author objects in JSON-LD.
    /// </summary>
    private static string? GetJsonLdAuthor(JsonElement? article)
    {
        if (!article.HasValue ||
            !article.Value.TryGetProperty("author", out var author))
            return null;

        if (author.ValueKind == JsonValueKind.String)
            return CleanText(author.GetString());

        if (author.ValueKind == JsonValueKind.Object)
            return GetJsonLdString(author, "name");

        if (author.ValueKind == JsonValueKind.Array)
        {
            var authors = author.EnumerateArray()
                .Select(x =>
                {
                    if (x.ValueKind == JsonValueKind.String)
                        return CleanText(x.GetString());

                    return GetJsonLdString(x, "name");
                })
                .Where(x => !string.IsNullOrWhiteSpace(x));

            return string.Join(", ", authors);
        }

        return null;
    }

    /// <summary>
    /// JSON-LD image can be a URL string, an ImageObject,
    /// or an array of images.
    /// </summary>
    private static string? GetJsonLdImage(JsonElement? article)
    {
        if (!article.HasValue ||
            !article.Value.TryGetProperty("image", out var image))
            return null;

        if (image.ValueKind == JsonValueKind.String)
            return image.GetString();

        if (image.ValueKind == JsonValueKind.Object)
            return GetJsonLdString(image, "url")
                ?? GetJsonLdString(image, "contentUrl");

        if (image.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in image.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                    return item.GetString();

                if (item.ValueKind == JsonValueKind.Object)
                {
                    var url = GetJsonLdString(item, "url")
                        ?? GetJsonLdString(item, "contentUrl");

                    if (!string.IsNullOrWhiteSpace(url))
                        return url;
                }
            }
        }

        return null;
    }

    // ---------------------------------------------------------
    // HTML METADATA EXTRACTION
    // ---------------------------------------------------------

    /// <summary>
    /// Reads metadata using either the name or property attribute.
    /// Supports Open Graph and standard HTML metadata.
    /// </summary>
    private static string? GetMetaContent(
        HtmlDocument document,
        string metadataName)
    {
        var metaNodes = document.DocumentNode.SelectNodes("//meta[@content]");

        if (metaNodes == null)
            return null;

        foreach (var node in metaNodes)
        {
            var name = node.GetAttributeValue("name", "");
            var property = node.GetAttributeValue("property", "");

            if (string.Equals(name, metadataName,
                    StringComparison.OrdinalIgnoreCase) ||
                string.Equals(property, metadataName,
                    StringComparison.OrdinalIgnoreCase))
            {
                return CleanText(node.GetAttributeValue("content", ""));
            }
        }

        return null;
    }

    private static string? GetTimeAttribute(HtmlDocument document)
    {
        var timeNode = document.DocumentNode.SelectSingleNode(
            "//article//time[@datetime] | //time[@datetime]");

        return CleanText(timeNode?.GetAttributeValue("datetime", ""));
    }

    // ---------------------------------------------------------
    // ARTICLE CONTENT EXTRACTION
    // ---------------------------------------------------------

    /// <summary>
    /// Extracts paragraphs from article/main/body as a fallback
    /// when structured articleBody information is unavailable.
    /// </summary>
    private static string? ExtractArticleContent(HtmlDocument document)
    {
        var articleNode =
            document.DocumentNode.SelectSingleNode("//article")
            ?? document.DocumentNode.SelectSingleNode("//main")
            ?? document.DocumentNode.SelectSingleNode("//body");

        if (articleNode == null)
            return null;

        // Remove elements that are unlikely to contain article content.
        var unwantedNodes = articleNode.SelectNodes(
            ".//script | .//style | .//noscript | .//nav | " +
            ".//header | .//footer | .//aside | .//form");

        if (unwantedNodes != null)
        {
            foreach (var node in unwantedNodes.ToList())
                node.Remove();
        }

        // Extract article paragraphs.
        var paragraphs = articleNode.SelectNodes(".//p");

        if (paragraphs == null)
            return null;

        var content = paragraphs
            .Select(x => CleanText(x.InnerText))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        var combinedContent = string.Join(
            Environment.NewLine,
            content);

        return string.IsNullOrWhiteSpace(combinedContent)
            ? null
            : combinedContent;
    }

    // ---------------------------------------------------------
    // COMMON HELPERS
    // ---------------------------------------------------------

    /// <summary>
    /// Converts relative image URLs into absolute URLs.
    /// </summary>
    private static string? ResolveUrl(string? imageUrl, string pageUrl)
    {
        if (string.IsNullOrWhiteSpace(imageUrl))
            return null;

        if (Uri.TryCreate(imageUrl, UriKind.Absolute, out var absoluteUri) &&
            (absoluteUri.Scheme == Uri.UriSchemeHttp ||
             absoluteUri.Scheme == Uri.UriSchemeHttps))
        {
            return absoluteUri.AbsoluteUri;
        }

        if (Uri.TryCreate(pageUrl, UriKind.Absolute, out var baseUri) &&
            Uri.TryCreate(baseUri, imageUrl, out var resolvedUri) &&
            (resolvedUri.Scheme == Uri.UriSchemeHttp ||
             resolvedUri.Scheme == Uri.UriSchemeHttps))
        {
            return resolvedUri.AbsoluteUri;
        }

        return null;
    }

    /// <summary>
    /// Decodes HTML entities and normalizes whitespace.
    /// </summary>
    private static string? CleanText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var decoded = HtmlEntity.DeEntitize(value);

        return Regex.Replace(decoded, @"\s+", " ").Trim();
    }
}
