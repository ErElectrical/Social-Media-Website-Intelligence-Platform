
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;
using SocialWebIntelligence.Infrastructure.Collectors.Websites;

namespace SocialWebIntelligence.Infrastructure.Collectors.Websites;

/// <summary>
/// Retrieves website content through an already-running Chrome browser
/// using Chrome DevTools Protocol (CDP).
///
/// WHY THIS PROVIDER EXISTS:
/// The existing HttpClient collector can sometimes receive responses such as
/// 403 Access Denied, or retrieve HTML that does not contain the product data.
///
/// In those situations, we want the option to retry collection through a
/// real Chrome browser session rather than immediately giving up.
///
/// This provider connects to Chrome that was started separately using our
/// Start-CdpChrome.ps1 script. It does not launch or manage Chrome itself.
///
/// ROLE IN SOCIALWEBINTELLIGENCE:
/// HtmlProductExtractor will use this provider as a browser-based fallback
/// after an unsuccessful or incomplete HTTP collection attempt.
///
/// IMPORTANT:
/// CDP does not guarantee that a website will allow access. The website may
/// still return 403, 429, CAPTCHA, or another restriction.
/// </summary>
public class CdpWebsiteContentProvider : IPlaywrightWebsiteContentProvider
{
    private readonly ILogger<CdpWebsiteContentProvider> _logger;

    /// <summary>
    /// Local CDP endpoint exposed by the Chrome instance started through
    /// Start-CdpChrome.ps1.
    ///
    /// We deliberately use 127.0.0.1 so the debugging interface is accessed
    /// locally instead of exposing it to other network machines.
    /// </summary>
    private const string CdpEndpoint = "http://127.0.0.1:9222";

    /// <summary>
    /// Creates the provider and receives the application logger through
    /// dependency injection.
    ///
    /// Logging is useful for diagnosing browser connection failures,
    /// navigation problems, and unsuccessful website responses.
    /// </summary>
    public CdpWebsiteContentProvider(
        ILogger<CdpWebsiteContentProvider> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Connects to the existing Chrome instance, opens the requested URL,
    /// waits for the initial page rendering, and returns the resulting HTML.
    ///
    /// We return the response status and final URL along with the HTML
    /// because the extractor and collection-attempt service need these
    /// details for diagnostics and collection history.
    /// </summary>
    public async Task<WebsitePageContent> GetPageAsync(
        string url,
        CancellationToken cancellationToken = default)
    {
        IPlaywright? playwright = null;
        IPage? page = null;

        try
        {
            // Avoid starting browser work if the caller has already cancelled
            // the collection operation.
            cancellationToken.ThrowIfCancellationRequested();

            // Create a Playwright client. This client communicates with Chrome;
            // it does not start a new browser process.
            playwright = await Playwright.CreateAsync();

            // Connect to the Chrome process started by our PowerShell script.
            // This allows the collector to reuse that browser session.
            var browser = await playwright.Chromium.ConnectOverCDPAsync(
                CdpEndpoint);

            // CDP connects to an existing browser, so reuse one of its
            // existing contexts instead of creating a new browser instance.
            var context = browser.Contexts.FirstOrDefault();

            if (context == null)
            {
                throw new InvalidOperationException(
                    "No browser context was found in the CDP Chrome instance.");
            }

            // Create a dedicated tab for this collection attempt.
            // This avoids navigating or modifying the user's existing tabs.
            page = await context.NewPageAsync();

            // Navigate to the requested product or website page.
            // DOMContentLoaded gives us the initial document without waiting
            // indefinitely for analytics, advertisements, or other resources.
            var response = await page.GotoAsync(
                url,
                new PageGotoOptions
                {
                    WaitUntil = WaitUntilState.DOMContentLoaded,
                    Timeout = 30000
                });

            // Check cancellation again after navigation.
            cancellationToken.ThrowIfCancellationRequested();

            // Some websites populate product information using JavaScript
            // shortly after the initial document has loaded.
            // This short wait gives those scripts time to update the DOM.
            await page.WaitForTimeoutAsync(2000);

            // Retrieve the current rendered DOM, rather than only the original
            // HTML response. This is useful when product information is
            // inserted dynamically by JavaScript.
            var html = await page.ContentAsync();

            // Capture response information for diagnostics.
            // A null response can occur for some navigation scenarios.
            var statusCode = response?.Status ?? 0;
            var finalUrl = page.Url;

            _logger.LogInformation(
                "CDP collection completed. URL: {Url}, Status: {StatusCode}",
                finalUrl,
                statusCode);

            // Return the same content structure used by the existing
            // HTTP and Playwright providers. This allows HtmlProductExtractor
            // to reuse its existing HTML parsing logic.
            return new WebsitePageContent(
                html,
                statusCode,
                finalUrl);
        }
        catch (Exception ex)
        {
            // Keep the original exception so the calling extractor can
            // decide how to record and handle this failed fallback attempt.
            _logger.LogError(
                ex,
                "CDP collection failed for URL: {Url}",
                url);

            throw;
        }
        finally
        {
            // Close only the tab created by this provider.
            // Do not close the entire browser because Chrome is managed
            // externally by Start-CdpChrome.ps1 and may contain other tabs.
            if (page != null)
            {
                await page.CloseAsync();
            }

            // Release the Playwright client resources.
            // We intentionally do not call browser.CloseAsync() because
            // the Chrome process belongs to the external startup script.
            playwright?.Dispose();
        }
    }
}
