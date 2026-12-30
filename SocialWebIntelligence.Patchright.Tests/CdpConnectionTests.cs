
using System.Diagnostics;
using Microsoft.Playwright;
using Xunit;
using Xunit.Abstractions;

namespace SocialWebIntelligence.Patchright.Tests;

/// <summary>
/// Tests Patchright's ability to connect to an existing Chrome browser
/// using Chrome DevTools Protocol (CDP).
/// </summary>
public class CdpConnectionTests
{
    private readonly ITestOutputHelper _output;

    public CdpConnectionTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public async Task Should_Connect_Through_CDP_And_Collect_Croma_Page()
    {
        const string cdpEndpoint = "http://127.0.0.1:9222";

        const string targetUrl =
            "https://www.croma.com/phones-and-wearables/mobile-phones/android-phones/c/95";

        // Connect to the externally running Chrome instance.
        using var playwright = await Playwright.CreateAsync();

        var browser = await playwright.Chromium.ConnectOverCDPAsync(
            cdpEndpoint);

        var context = browser.Contexts.FirstOrDefault();

        Assert.NotNull(context);

        // Open a new tab in the existing browser context.
        var page = await context!.NewPageAsync();

        try
        {
            var stopwatch = Stopwatch.StartNew();

            _output.WriteLine($"Target URL: {targetUrl}");

            // Navigate to Croma and capture its main document response.
            var response = await page.GotoAsync(
                targetUrl,
                new PageGotoOptions
                {
                    WaitUntil = WaitUntilState.DOMContentLoaded,
                    Timeout = 60000
                });

            stopwatch.Stop();

            // Collect page information.
            var title = await page.TitleAsync();
            var html = await page.ContentAsync();
            var finalUrl = page.Url;

            string bodyText;

            try
            {
                bodyText = await page.Locator("body").InnerTextAsync(
                    new LocatorInnerTextOptions
                    {
                        Timeout = 10000
                    });
            }
            catch
            {
                bodyText = string.Empty;
            }

            // Look for basic product-related information.
            bool containsPrice =
                bodyText.Contains("₹") ||
                bodyText.Contains("price", StringComparison.OrdinalIgnoreCase);

            bool containsProduct =
                bodyText.Contains("Samsung", StringComparison.OrdinalIgnoreCase) ||
                bodyText.Contains("iPhone", StringComparison.OrdinalIgnoreCase) ||
                bodyText.Contains("product", StringComparison.OrdinalIgnoreCase);

            // Print diagnostic information.
            _output.WriteLine("");
            _output.WriteLine("========== CDP TEST RESULT ==========");
            _output.WriteLine($"HTTP Status       : {response?.Status}");
            _output.WriteLine($"Response OK       : {response?.Ok}");
            _output.WriteLine($"Final URL         : {finalUrl}");
            _output.WriteLine($"Page Title        : {title}");
            _output.WriteLine($"HTML Length       : {html.Length}");
            _output.WriteLine($"Body Text Length  : {bodyText.Length}");
            _output.WriteLine($"Navigation Time   : {stopwatch.ElapsedMilliseconds} ms");
            _output.WriteLine($"Contains Price    : {containsPrice}");
            _output.WriteLine($"Contains Product  : {containsProduct}");
            _output.WriteLine("====================================");

            // This is a diagnostic test. HTTP 403 is a result to record,
            // not an assertion failure.
            Assert.NotNull(response);
        }
        finally
        {
            // Close only the tab created by this test.
            await page.CloseAsync();

            // Do not close the externally managed Chrome browser.
        }
    }
}
