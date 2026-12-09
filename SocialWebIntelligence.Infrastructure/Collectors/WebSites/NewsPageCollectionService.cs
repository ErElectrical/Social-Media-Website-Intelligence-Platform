
using SocialWebIntelligence.Core.DTOs;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SocialWebIntelligence.Infrastructure.Collectors.Websites;

/// <summary>
/// Downloads an individual news article and extracts structured information.
/// Uses the existing website content provider, allowing HTTP and Playwright
/// fallback without duplicating downloading logic.
/// This service does not persist information in the database.
/// </summary>
public class NewsPageCollectionService
{
    private readonly IWebsiteContentProvider _contentProvider;
    private readonly NewsInformationExtractor _newsInformationExtractor;

    public NewsPageCollectionService(
        IWebsiteContentProvider contentProvider,
        NewsInformationExtractor newsInformationExtractor)
    {
        _contentProvider = contentProvider;
        _newsInformationExtractor = newsInformationExtractor;
    }

    /// <summary>
    /// Downloads a news article, extracts its information and generates
    /// a hash that can later be used for change detection.
    /// </summary>
    public async Task<NewsPageCollectionResult> CollectAsync(
        string pageUrl,
        CancellationToken cancellationToken = default)
    {
        // Validate the supplied article URL.
        if (!Uri.TryCreate(pageUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp &&
             uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException(
                "A valid HTTP or HTTPS article URL is required.",
                nameof(pageUrl));
        }

        // Download article content through the existing hybrid provider.
        // Playwright fallback is handled internally by the provider.
        var pageContent = await _contentProvider.GetPageAsync(
            uri.AbsoluteUri,
            cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();

        // Reject unsuccessful HTTP responses.
        if (pageContent.StatusCode < 200 ||
            pageContent.StatusCode >= 300)
        {
            throw new HttpRequestException(
                $"News article request failed. " +
                $"URL: {pageContent.FinalUrl} | " +
                $"Status code: {pageContent.StatusCode}");
        }

        // Extract structured article information from downloaded HTML.
        var newsInformation = _newsInformationExtractor.Extract(
            pageContent.Html,
            pageContent.FinalUrl);

        // Serialize only extracted information.
        // This prevents irrelevant HTML changes from triggering
        // a new database snapshot.
        var serializedInformation = JsonSerializer.Serialize(
            newsInformation,
            new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });

        // Generate SHA-256 hash for future change detection.
        var contentHash = Convert.ToHexString(
            SHA256.HashData(
                Encoding.UTF8.GetBytes(serializedInformation)));

        // Return extracted article information and collection metadata.
        return new NewsPageCollectionResult
        {
            PageUrl = pageContent.FinalUrl,
            PageTitle = newsInformation.Title,
            HttpStatusCode = pageContent.StatusCode,
            ContentHash = contentHash,
            NewsInformation = newsInformation
        };
    }
}
