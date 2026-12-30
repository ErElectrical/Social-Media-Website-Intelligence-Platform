
using Microsoft.Playwright;
using Xunit;
using Xunit.Abstractions;
using System.Diagnostics;

namespace SocialWebIntelligence.Tests;

public class BrowserComparisonTests
{
    private readonly ITestOutputHelper _output;

    public BrowserComparisonTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Theory]
    [InlineData("https://example.com")]
    [InlineData("https://www.wikipedia.org")]
    [InlineData("https://www.croma.com/phones-and-wearables/mobile-phones/android-phones/c/95")]
    public async Task Test_Website_Access(string url)
    {
        using var playwright = await Playwright.CreateAsync();

        await using var browser = await playwright.Chromium.LaunchAsync(
            new BrowserTypeLaunchOptions
            {
                Headless = true
            });

        var page = await browser.NewPageAsync();
        var stopwatch = Stopwatch.StartNew();

        try
        {
            var response = await page.GotoAsync(
                url,
                new PageGotoOptions
                {
                    WaitUntil = WaitUntilState.DOMContentLoaded,
                    Timeout = 60000
                });

            stopwatch.Stop();

            var title = await page.TitleAsync();
            var html = await page.ContentAsync();

            _output.WriteLine("-----------------------------------");
            _output.WriteLine("Browser: Standard Playwright");
            _output.WriteLine($"URL: {url}");
            _output.WriteLine($"HTTP Status: {response?.Status}");
            _output.WriteLine($"Final URL: {page.Url}");
            _output.WriteLine($"Title: {title}");
            _output.WriteLine($"HTML Length: {html.Length}");
            _output.WriteLine($"Navigation Time: {stopwatch.ElapsedMilliseconds} ms");
        }
        catch (Exception ex)
        {
            stopwatch.Stop();

            _output.WriteLine($"URL: {url}");
            _output.WriteLine($"Error: {ex.Message}");
            _output.WriteLine($"Elapsed: {stopwatch.ElapsedMilliseconds} ms");
        }
        finally
        {
            await page.CloseAsync();
        }
    }
}
