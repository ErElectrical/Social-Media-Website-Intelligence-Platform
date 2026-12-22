
using Microsoft.Extensions.Logging;
using SocialWebIntelligence.Infrastructure.Collectors.Websites;
using Xunit.Abstractions;

namespace SocialWebIntelligence.Tests;

/// <summary>
/// Checks whether Playwright can render Croma's product page
/// and retrieve its HTML without interacting with the pincode popup.
/// </summary>
public class CromaPlaywrightTests
{
    private readonly ITestOutputHelper _output;

    public CromaPlaywrightTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public async Task LoadCromaProductPage_WithPlaywright()
    {
        // Create the existing Playwright provider.
        // This provider manages browser launching and page rendering internally.
        var provider = new PlaywrightWebsiteContentProvider();

        const string url =
            "https://www.croma.com/vivo-t5x-5g-8gb-ram-128gb-cyber-green-/p/322101";

        var page = await provider.GetPageAsync(url);

        _output.WriteLine($"HTTP Status: {page.StatusCode}");
        _output.WriteLine($"Final URL: {page.FinalUrl}");
        _output.WriteLine($"HTML Length: {page.Html.Length}");

        _output.WriteLine(
            $"Contains product name: {page.Html.Contains("Vivo T5X", StringComparison.OrdinalIgnoreCase)}");

        _output.WriteLine(
            $"Contains JSON-LD: {page.Html.Contains("application/ld+json", StringComparison.OrdinalIgnoreCase)}");

        _output.WriteLine(
            $"Contains price metadata: {page.Html.Contains("price", StringComparison.OrdinalIgnoreCase)}");

        Assert.NotEmpty(page.Html);
    }
}
