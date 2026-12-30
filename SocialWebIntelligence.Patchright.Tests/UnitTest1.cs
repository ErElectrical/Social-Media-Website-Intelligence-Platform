
using Microsoft.Playwright;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace SocialWebIntelligence.Patchright.Tests;

public class PatchrightBrowserTests
{
    private readonly ITestOutputHelper _output;

    public PatchrightBrowserTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public async Task Croma_Should_Load_And_Report_Diagnostics()
    {
        using var playwright = await Playwright.CreateAsync();

        await using var browser = await playwright.Chromium.LaunchAsync(
            new BrowserTypeLaunchOptions
            {
                Headless = true
            });

        var page = await browser.NewPageAsync();

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            var response = await page.GotoAsync(
                "https://www.croma.com/phones-and-wearables/mobile-phones/android-phones/c/95",
                new PageGotoOptions
                {
                    WaitUntil = WaitUntilState.DOMContentLoaded,
                    Timeout = 60000
                });

            stopwatch.Stop();

            var title = await page.TitleAsync();
            var finalUrl = page.Url;
            var html = await page.ContentAsync();

            _output.WriteLine($"HTTP Status: {response?.Status}");
            _output.WriteLine($"Final URL: {finalUrl}");
            _output.WriteLine($"Page Title: {title}");
            _output.WriteLine($"HTML Length: {html.Length}");
            _output.WriteLine($"Navigation Time: {stopwatch.ElapsedMilliseconds} ms");

            // Basic indicators only; these do not prove CAPTCHA absence.
            var challengeDetected =
                html.Contains("captcha", StringComparison.OrdinalIgnoreCase) ||
                html.Contains("verify you are human", StringComparison.OrdinalIgnoreCase) ||
                html.Contains("access denied", StringComparison.OrdinalIgnoreCase);

            _output.WriteLine($"Possible Challenge Detected: {challengeDetected}");

            Assert.False(string.IsNullOrWhiteSpace(title));
        }
        catch (Exception ex)
        {
            stopwatch.Stop();

            _output.WriteLine($"Navigation failed: {ex.Message}");
            _output.WriteLine($"Elapsed: {stopwatch.ElapsedMilliseconds} ms");

            throw;
        }
        finally
        {
            await page.CloseAsync();
        }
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
            _output.WriteLine("Browser: Patchright");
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
