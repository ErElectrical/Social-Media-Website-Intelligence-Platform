
using Microsoft.Playwright;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace SocialWebIntelligence.Infrastructure.Collectors.Websites;

public sealed class PlaywrightWebsiteContentProvider
    : IWebsiteContentProvider
{
    public async Task<WebsitePageContent> GetPageAsync(
        string url,
        CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp &&
             uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException(
                "A valid HTTP or HTTPS URL is required.",
                nameof(url));
        }

        cancellationToken.ThrowIfCancellationRequested();

        using var playwright = await Playwright.CreateAsync();

        await using var browser = await playwright.Chromium.LaunchAsync(
            new BrowserTypeLaunchOptions
            {
                Headless = true
            });

        var page = await browser.NewPageAsync();

        try
        {
            var response = await page.GotoAsync(
                uri.ToString(),
                new PageGotoOptions
                {
                    WaitUntil = WaitUntilState.DOMContentLoaded,
                    Timeout = 30000
                });

            cancellationToken.ThrowIfCancellationRequested();

            await Task.Delay(3000, cancellationToken);

            // Allow JavaScript and background requests to render.
            try
            {
                await page.WaitForLoadStateAsync(
                    LoadState.NetworkIdle,
                    new PageWaitForLoadStateOptions
                    {
                        Timeout = 50000
                    });
            }
            catch (TimeoutException)
            {
                // Some websites never reach network idle.
                // Continue with a short rendering delay.
                await page.WaitForTimeoutAsync(1500);
            }

            cancellationToken.ThrowIfCancellationRequested();

            //var html = await page.ContentAsync();
            //var finalUrl = page.Url;

            //return new WebsitePageContent(
            //    html,
            //    response?.Status ?? 0,
            //    finalUrl);

            // A browser may successfully render an error page.
            // Do not treat an unsuccessful HTTP response as successful collection.
            if (response != null && !response.Ok)
            {
                throw new HttpRequestException(
                    $"Browser navigation returned HTTP {response.Status}.",
                    null,
                    (System.Net.HttpStatusCode)response.Status);
            }

            var html = await page.ContentAsync();
            var finalUrl = page.Url;

            return new WebsitePageContent(
                html,
                response?.Status ?? 0,
                finalUrl);
        }
        finally
        {
            await page.CloseAsync();
        }
    }
}
