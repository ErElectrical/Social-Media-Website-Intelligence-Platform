
using HtmlAgilityPack;
using Microsoft.Extensions.Logging;
using System.Net.Http;

namespace SocialWebIntelligence.Infrastructure.Collectors.Websites;

public sealed class HybridWebsiteContentProvider : IWebsiteContentProvider
{
    private readonly HttpClientWebsiteContentProvider _httpProvider;
    private readonly PlaywrightWebsiteContentProvider _playwrightProvider;
    private readonly ILogger<HybridWebsiteContentProvider> _logger;

    public HybridWebsiteContentProvider(
        HttpClientWebsiteContentProvider httpProvider,
        PlaywrightWebsiteContentProvider playwrightProvider,
        ILogger<HybridWebsiteContentProvider> logger)
    {
        _httpProvider = httpProvider;
        _playwrightProvider = playwrightProvider;
        _logger = logger;
    }

    public async Task<WebsitePageContent> GetPageAsync(
        string url,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var content = await _httpProvider.GetPageAsync(
                url, cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();

            if (!IsLikelyIncompleteHtml(content.Html))
            {
                _logger.LogDebug(
                    "HTTP returned sufficient HTML for {Url}.",
                    url);

                return content;
            }

            _logger.LogInformation(
                "Potentially incomplete HTML detected for {Url}. Trying Playwright.",
                url);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        //catch (HttpRequestException ex)
        //{
        //    _logger.LogWarning(
        //        ex,
        //        "HttpClient failed for {Url}. Trying Playwright.",
        //        url);
        //}

        // These responses indicate that the website has explicitly
        // denied access or that the requested page does not exist.
        // Retrying through Playwright is not useful in these cases.
        catch (HttpRequestException ex)
            when (ex.StatusCode == System.Net.HttpStatusCode.Forbidden ||
                  ex.StatusCode == System.Net.HttpStatusCode.Unauthorized ||
                  ex.StatusCode == System.Net.HttpStatusCode.NotFound ||
                  ex.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
        {
            _logger.LogWarning(
                "Website access rejected. URL: {Url}, HTTP Status: {StatusCode}",
                url,
                (int?)ex.StatusCode);

            throw;
        }

        // Other HTTP failures can still use the browser fallback.
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(
                ex,
                "HttpClient failed for {Url}. Trying Playwright.",
                url);
        }
        catch (TaskCanceledException ex)
        {
            _logger.LogWarning(
                ex,
                "HttpClient timed out for {Url}. Trying Playwright.",
                url);
        }

        cancellationToken.ThrowIfCancellationRequested();

        var renderedContent = await _playwrightProvider.GetPageAsync(
            url, cancellationToken);

        _logger.LogInformation(
            "Playwright returned rendered HTML for {Url}.",
            url);

        return renderedContent;
    }
    public Task<WebsitePageContent> GetPageWithBrowserAsync(
    string url,
    CancellationToken cancellationToken = default)
    {
        return _playwrightProvider.GetPageAsync(url, cancellationToken);
    }

    private static bool IsLikelyIncompleteHtml(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return true;

        var document = new HtmlDocument();
        document.LoadHtml(html);

        var body = document.DocumentNode.SelectSingleNode("//body");

        if (body == null)
            return true;

        var visibleText = HtmlEntity.DeEntitize(
            body.InnerText ?? string.Empty);

        var normalizedText = string.Join(
            " ",
            visibleText.Split(
                (char[]?)null,
                StringSplitOptions.RemoveEmptyEntries));

        var scriptCount = document.DocumentNode
            .SelectNodes("//script")?.Count ?? 0;

        // Likely an empty JavaScript application shell.
        return normalizedText.Length < 500 && scriptCount > 0;
    }
}
