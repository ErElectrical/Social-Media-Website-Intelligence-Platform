
using Microsoft.Extensions.Logging.Abstractions;
using SocialWebIntelligence.Infrastructure.Collectors.Websites;
using Xunit;

namespace SocialWebIntelligence.Patchright.Tests;

/// <summary>
/// Integration tests for the production CDP website content provider.
///
/// These tests require Chrome to be running through Start-CdpChrome.ps1.
/// They verify the connection and HTML retrieval independently of
/// HtmlProductExtractor and the database.
/// </summary>
public class CdpWebsiteContentProviderTests
{
    /// <summary>
    /// Verifies that the provider can connect to the existing Chrome browser
    /// and retrieve the rendered HTML of a publicly accessible test page.
    /// </summary>
    [Fact]
    public async Task GetPageAsync_ExampleWebsite_ReturnsPageContent()
    {
        // Arrange: create the production provider with a test logger.
        var provider = new CdpWebsiteContentProvider(
            NullLogger<CdpWebsiteContentProvider>.Instance);

        //var provider = new CdpWebsiteContentProvider

        // Act: retrieve a simple, stable test website through CDP.
        var result = await provider.GetPageAsync(
            "https://example.com");

        // Assert: verify that useful page content was returned.
        Assert.NotNull(result);
        Assert.Equal(200, result.StatusCode);
        Assert.Contains("Example Domain", result.Html);
        Assert.Contains("example.com", result.FinalUrl);
    }
}
