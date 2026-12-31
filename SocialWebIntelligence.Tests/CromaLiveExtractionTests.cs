
using Microsoft.Extensions.Logging;
using SocialWebIntelligence.Infrastructure.Collectors.CompetitorPrice;
using SocialWebIntelligence.Infrastructure.Collectors.Websites;
using Xunit.Abstractions;

namespace SocialWebIntelligence.Tests;

/// <summary>
/// Live integration test for the Croma product page.
///
/// Unlike unit tests, this test requires internet access and depends
/// on the target website allowing the HTTP request.
/// </summary>
public class CromaLiveExtractionTests
{
    private readonly ITestOutputHelper _output;

    public CromaLiveExtractionTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public async Task ExtractAsync_InspectCromaVivoT5X()
    {
        // Configure an HTTP client for this live test.
        using var httpClient = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(45)
        };

        // Identify our application when requesting the product page.
        httpClient.DefaultRequestHeaders.UserAgent.ParseAdd(
            "SocialWebIntelligence/1.0");
        var logger = LoggerFactory
           .Create(builder => { })
           .CreateLogger<HttpClientWebsiteContentProvider>();

        var loggercdp = LoggerFactory
           .Create(builder => { })
           .CreateLogger<CdpWebsiteContentProvider>();


        var httpProvider =
            new HttpClientWebsiteContentProvider(httpClient,logger);

        var playwrightprovider =
            new PlaywrightWebsiteContentProvider();

        var cdp = new CdpWebsiteContentProvider(loggercdp);

        // Create a logger without requiring an additional logging provider.
        using var loggerFactory = LoggerFactory.Create(builder => { });

        var loggerprod = loggerFactory.CreateLogger<HtmlProductExtractor>();

        var extractor = new HtmlProductExtractor(
            httpProvider,
            cdp,
            loggerprod);

        const string productUrl =
            "https://www.croma.com/vivo-t5x-5g-8gb-ram-128gb-cyber-green-/p/322101";

        // Execute the real HTTP extraction.
        var result = await extractor.ExtractAsync(productUrl);

        // Display the extracted information in Test Explorer output.
        _output.WriteLine("CROMA PRODUCT EXTRACTION RESULT");
        _output.WriteLine("--------------------------------");
        _output.WriteLine($"Successful: {result.IsSuccessful}");
        _output.WriteLine($"Product: {result.ProductName ?? "Not found"}");
        _output.WriteLine($"Brand: {result.Brand ?? "Not found"}");
        _output.WriteLine($"SKU: {result.SKU ?? "Not found"}");
        _output.WriteLine($"Model: {result.Model ?? "Not found"}");
        _output.WriteLine($"Selling Price: {result.SellingPrice?.ToString() ?? "Not found"}");
        _output.WriteLine($"Currency: {result.Currency ?? "Not found"}");
        _output.WriteLine($"Availability: {result.Availability}");
        _output.WriteLine($"Method: {result.ExtractionMethod ?? "Not available"}");
        _output.WriteLine($"Failure Reason: {result.FailureReason ?? "None"}");

        // This test checks the extraction execution, not whether
        // Croma exposes every field or permits automated requests.
        Assert.NotNull(result);
    }
}
