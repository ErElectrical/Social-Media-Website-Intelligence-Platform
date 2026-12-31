
using Microsoft.AspNetCore.Identity;
using Microsoft.Playwright;
using System.Net;
using SocialWebIntelligence.Core.DTOs;

namespace SocialWebIntelligence.Infrastructure.Collectors.SocialMedia.YouTube;

/// <summary>
/// Connects to an existing Chrome browser through Chrome DevTools
/// Protocol (CDP) and inspects a permitted public web page.
///
/// RESPONSIBILITIES:
/// - Connect to an already running Chrome instance.
/// - Navigate to a validated HTTP/HTTPS URL.
/// - Read the rendered page title, visible text and HTML.
///
/// IMPORTANT:
/// This provider does not launch Chrome or manage its process.
/// Chrome must be started separately with remote debugging enabled.
/// </summary>
public sealed class YouTubeCdpBrowserProvider
{
    /// <summary>
    /// Connects to Chrome through CDP and captures rendered page content.
    /// </summary>
    /// <param name="cdpEndpoint">
    /// Local Chrome debugging endpoint, normally http://127.0.0.1:9222.
    /// </param>
    /// <param name="url">Public page URL to inspect.</param>
    /// <param name="cancellationToken">Caller cancellation token.</param>
    public async Task<YouTubeBrowserPageResult> InspectPageAsync(
        string cdpEndpoint,
        string url,
        CancellationToken cancellationToken = default)
    {
        // Only allow a local CDP endpoint. Exposing Chrome's debugging
        // endpoint to other machines can give them control of the browser.
        if (!Uri.TryCreate(cdpEndpoint, UriKind.Absolute, out var cdpUri) ||
            (cdpUri.Scheme != Uri.UriSchemeHttp &&
             cdpUri.Scheme != Uri.UriSchemeHttps) ||
            !cdpUri.IsLoopback)
        {
            throw new ArgumentException(
                "A valid local Chrome CDP endpoint is required.",
                nameof(cdpEndpoint));
        }

        // Validate the page URL before opening a browser connection.
        if (!Uri.TryCreate(url, UriKind.Absolute, out var pageUri) ||
            (pageUri.Scheme != Uri.UriSchemeHttp &&
             pageUri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException(
                "A valid HTTP or HTTPS page URL is required.",
                nameof(url));
        }

        cancellationToken.ThrowIfCancellationRequested();

        // Create the Playwright client. This connects to Chrome; it does
        // not launch another browser process.
        using var playwright = await Playwright.CreateAsync();

        var browser = await playwright.Chromium.ConnectOverCDPAsync(
            cdpUri.ToString(),
            new BrowserTypeConnectOverCDPOptions
            {
                Timeout = 10000
            });

        // Reuse Chrome's existing default context when available.
        // This is useful when Chrome was launched with a dedicated profile.
        var context = browser.Contexts.FirstOrDefault()
                      ?? await browser.NewContextAsync();

        var page = await context.NewPageAsync();

        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Wait for the initial document to load. We deliberately avoid
            // NetworkIdle because YouTube and other modern sites can keep
            // background network connections open.
            var response = await page.GotoAsync(
                pageUri.ToString(),
                new PageGotoOptions
                {
                    WaitUntil = WaitUntilState.DOMContentLoaded,
                    Timeout = 30000
                });

            cancellationToken.ThrowIfCancellationRequested();

            if (response != null && !response.Ok)
            {
                throw new HttpRequestException(
                    $"Browser navigation returned HTTP {response.Status}.",
                    null,
                    (HttpStatusCode)response.Status);
            }

            // Read the rendered DOM and visible page text.
            var pageTitle = await page.TitleAsync();
            var visibleText = await page.Locator("body").InnerTextAsync();
            var html = await page.ContentAsync();

            cancellationToken.ThrowIfCancellationRequested();

            return new YouTubeBrowserPageResult
            {
                FinalUrl = page.Url,
                PageTitle = pageTitle,
                VisibleText = visibleText,
                Html = html,
                StatusCode = response?.Status ?? 0
            };
        }
        finally
        {
            // Close only the page created by this operation.
            // Do not close the user's dedicated Chrome browser session.
            await page.CloseAsync();
        }
    }
}
