
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SocialWebIntelligence.Infrastructure.Collectors.Websites;
using SocialWebIntelligence.Infrastructure.Collectors.WebSites;
using Xunit;

namespace SocialWebIntelligence.Tests;

public class WebsiteContactCollectionServiceTests
{
    [Fact]
    public async Task CollectAsync_ReturnsExtractedContactInformation()
    {
        // Arrange: Homepage HTML.
        var homePageHtml = """
            <html>
                <body>
                    <h1>Example Company</h1>
                    <a href="/contact-us">Contact Us</a>
                </body>
            </html>
            """;

        // Arrange: Contact page HTML.
        var contactPageHtml = """
            <html>
                <body>
                    <h1>Contact Us</h1>
                    <p>Email: info@example.com</p>
                    <p>Phone: +91 9876543210</p>
                    <address>Bahadurgarh, Haryana, India</address>
                    <a href="https://www.linkedin.com/company/example">
                        LinkedIn
                    </a>
                </body>
            </html>
            """;

        // Use a fake provider to avoid real network requests.
        var contentProvider = new FakeWebsiteContentProvider(
            new Dictionary<string, string>
            {
                ["https://example.com"] = homePageHtml,
                ["https://example.com/contact-us"] = contactPageHtml
            });

        // Create the page discovery service.
        var discoveryService =
            new WebsitePageDiscoveryService(contentProvider);

        // Create the extractor.
        var extractor = new ContactInformationExtractor();

        // Hybrid provider is required by the current service constructor.
        // It is not expected to invoke Playwright in this test because
        // the fake provider already returns the contact information.

        var logger = LoggerFactory
           .Create(builder => { })
           .CreateLogger<HttpClientWebsiteContentProvider>();


        var httpProvider = new HttpClientWebsiteContentProvider(
            new HttpClient(),logger);

        var playwrightProvider = new PlaywrightWebsiteContentProvider();

        var hybridProvider = new HybridWebsiteContentProvider(
            httpProvider,
            playwrightProvider,
            NullLogger<HybridWebsiteContentProvider>.Instance);

        var collectionService = new WebsiteContactCollectionService(
            contentProvider,
            hybridProvider,
            discoveryService,
            extractor);

        // Act.
        var result = await collectionService.CollectAsync(
            "https://example.com");

        // Assert.
        Assert.NotNull(result);

        Assert.Contains(
            "info@example.com",
            result.ContactInformation.Emails);

        Assert.Contains(
            "+91 9876543210",
            result.ContactInformation.PhoneNumbers);

        Assert.Contains(
            "Bahadurgarh, Haryana, India",
            result.ContactInformation.Addresses);

        Assert.Contains(
            "LinkedIn",
            result.ContactInformation.SocialLinks.Keys);
    }

    [Fact]
    public async Task CollectAsync_ReturnsNull_WhenContactPageIsNotFound()
    {
        // Arrange: Homepage without a Contact Us link.
        var homePageHtml = """
            <html>
                <body>
                    <h1>Example Company</h1>
                    <a href="/about">About Us</a>
                </body>
            </html>
            """;

        var contentProvider = new FakeWebsiteContentProvider(
            new Dictionary<string, string>
            {
                ["https://example.com"] = homePageHtml
            });

        var discoveryService =
            new WebsitePageDiscoveryService(contentProvider);

        var extractor = new ContactInformationExtractor();

        var logger = LoggerFactory
           .Create(builder => { })
           .CreateLogger<HttpClientWebsiteContentProvider>();

        var httpProvider = new HttpClientWebsiteContentProvider(
            new HttpClient(), logger);

        var playwrightProvider = new PlaywrightWebsiteContentProvider();

        var hybridProvider = new HybridWebsiteContentProvider(
            httpProvider,
            playwrightProvider,
            NullLogger<HybridWebsiteContentProvider>.Instance);

        var collectionService = new WebsiteContactCollectionService(
            contentProvider,
            hybridProvider,
            discoveryService,
            extractor);

        // Act.
        var result = await collectionService.CollectAsync(
            "https://example.com");

        // Assert.
        Assert.Null(result);
    }

    /// <summary>
    /// Simulates website responses without making real HTTP requests.
    /// </summary>
    private sealed class FakeWebsiteContentProvider : IWebsiteContentProvider
    {
        private readonly Dictionary<string, string> _pages;

        public FakeWebsiteContentProvider(
            Dictionary<string, string> pages)
        {
            _pages = pages;
        }

        public Task<WebsitePageContent> GetPageAsync(
            string url,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!_pages.TryGetValue(url, out var html))
            {
                throw new HttpRequestException(
                    $"Test page not configured: {url}");
            }

            return Task.FromResult(
                new WebsitePageContent(html, 200, url));
        }
    }
}
