
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SocialWebIntelligence.Infrastructure.Collectors.Websites;
using SocialWebIntelligence.Infrastructure.Collectors.WebSites;
using System.Text.Json;
using Xunit;
using Xunit.Abstractions;

namespace SocialWebIntelligence.Tests;

public class WebsiteLiveCollectionTests
{
    private readonly ITestOutputHelper _output;

    public WebsiteLiveCollectionTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public async Task CollectAsync_ShouldExtractContactInformationFromLiveWebsite()
    {
        const string websiteUrl = "https://jasch.net.in/";

        // Create one HTTP client for actual website requests.
        using var httpClient = new HttpClient();

        httpClient.Timeout = TimeSpan.FromSeconds(30);

        httpClient.DefaultRequestHeaders.UserAgent.ParseAdd(
            "SocialWebIntelligence/1.0");


        var logger = LoggerFactory
           .Create(builder => { })
           .CreateLogger<HttpClientWebsiteContentProvider>();

        // Create the HTTP content provider.
        var httpProvider = new HttpClientWebsiteContentProvider(
            httpClient, logger);

        // Create the Playwright content provider.
        var playwrightProvider = new PlaywrightWebsiteContentProvider();

        // Create the hybrid provider.
        // It tries HTTP first and uses Playwright when required.
        var hybridProvider = new HybridWebsiteContentProvider(
            httpProvider,
            playwrightProvider,
            NullLogger<HybridWebsiteContentProvider>.Instance);

        // Page discovery now uses the hybrid provider.
        var discoveryService = new WebsitePageDiscoveryService(
            hybridProvider);

        // Create contact information extractor.
        var extractor = new ContactInformationExtractor();

        // Create the collection service with all four dependencies.
        var collectionService = new WebsiteContactCollectionService(
            hybridProvider,
            hybridProvider,
            discoveryService,
            extractor);

        _output.WriteLine($"Testing website: {websiteUrl}");

        // Execute the actual collection process.
        var result = await collectionService.CollectAsync(websiteUrl);

        if (result == null)
        {
            _output.WriteLine(
                "No Contact Us page was discovered on the homepage.");

            return;
        }

        // Display extracted information as formatted JSON.
        var json = JsonSerializer.Serialize(
            result,
            new JsonSerializerOptions
            {
                WriteIndented = true
            });

        _output.WriteLine("Extracted contact information:");
        _output.WriteLine(json);
    }
}
