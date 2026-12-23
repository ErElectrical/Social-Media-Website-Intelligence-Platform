
using System.Net;
using System.Text;
using Microsoft.Extensions.Logging;
using SocialWebIntelligence.Infrastructure.Collectors.CompetitorPrice;
using SocialWebIntelligence.Infrastructure.Collectors.Websites;

namespace SocialWebIntelligence.Tests;

/// <summary>
/// Tests product extraction from static HTML and JSON-LD.
///
/// A fake HTTP response is used so tests do not depend on
/// external websites or changing product information.
/// </summary>
public class HtmlProductExtractorTests
{
    /// <summary>
    /// Creates an extractor with a fake HTTP response containing
    /// the supplied HTML.
    ///
    /// This lets us test extraction logic without making real
    /// network requests.
    /// </summary>
    private static HtmlProductExtractor CreateExtractor(string html)
    {
        var handler = new FakeHttpMessageHandler(html);
        var httpClient = new HttpClient(handler);

        var provider = new HttpClientWebsiteContentProvider(httpClient);

        var logger = LoggerFactory
            .Create(builder => { })
            .CreateLogger<HtmlProductExtractor>();

        return new HtmlProductExtractor(provider, logger);
    }

    // TEST 1: Extract product information from JSON-LD.
    [Fact]
    public async Task ExtractAsync_ExtractsProductFromJsonLd()
    {
        var html = """
            <html>
                <head>
                    <script type="application/ld+json">
                    {
                        "@context": "https://schema.org",
                        "@type": "Product",
                        "name": "Vivo T5X 5G",
                        "brand": {
                            "@type": "Brand",
                            "name": "Vivo"
                        },
                        "sku": "VIVO-T5X-128",
                        "model": "T5X 5G",
                        "offers": {
                            "@type": "Offer",
                            "price": "15999",
                            "priceCurrency": "INR",
                            "availability": "https://schema.org/InStock"
                        }
                    }
                    </script>
                </head>
                <body></body>
            </html>
            """;

        var extractor = CreateExtractor(html);

        var result = await extractor.ExtractAsync(
            "https://example.com/product");

        Assert.True(result.IsSuccessful);
        Assert.Equal("Vivo T5X 5G", result.ProductName);
        Assert.Equal("Vivo", result.Brand);
        Assert.Equal("VIVO-T5X-128", result.SKU);
        Assert.Equal("T5X 5G", result.Model);
        Assert.Equal(15999m, result.SellingPrice);
        Assert.Equal("INR", result.Currency);
        Assert.Equal("InStock", result.Availability);
        Assert.Equal("JSON-LD", result.ExtractionMethod);
    }

    // TEST 2: Extract product information from an @graph structure.
    [Fact]
    public async Task ExtractAsync_FindsProductInsideGraph()
    {
        var html = """
            <html>
                <head>
                    <script type="application/ld+json">
                    {
                        "@context": "https://schema.org",
                        "@graph": [
                            {
                                "@type": "Organization",
                                "name": "Example Store"
                            },
                            {
                                "@type": "Product",
                                "name": "Example Laptop",
                                "offers": {
                                    "@type": "Offer",
                                    "price": "45000",
                                    "priceCurrency": "INR"
                                }
                            }
                        ]
                    }
                    </script>
                </head>
            </html>
            """;

        var extractor = CreateExtractor(html);

        var result = await extractor.ExtractAsync(
            "https://example.com/laptop");

        Assert.True(result.IsSuccessful);
        Assert.Equal("Example Laptop", result.ProductName);
        Assert.Equal(45000m, result.SellingPrice);
    }

    // TEST 3: Fall back to HTML metadata when JSON-LD lacks a price.
    [Fact]
    public async Task ExtractAsync_UsesHtmlMetadataWhenJsonLdPriceMissing()
    {
        var html = """
            <html>
                <head>
                    <script type="application/ld+json">
                    {
                        "@type": "Product",
                        "name": "Example Phone"
                    }
                    </script>

                    <meta property="og:price:amount" content="12999">
                    <meta property="og:price:currency" content="INR">
                </head>
            </html>
            """;

        var extractor = CreateExtractor(html);

        var result = await extractor.ExtractAsync(
            "https://example.com/phone");

        Assert.True(result.IsSuccessful);
        Assert.Equal("Example Phone", result.ProductName);
        Assert.Equal(12999m, result.SellingPrice);
        Assert.Equal("INR", result.Currency);
    }

    // TEST 4: Do not mark extraction successful when price is missing.
    [Fact]
    public async Task ExtractAsync_FailsWhenPriceIsMissing()
    {
        var html = """
            <html>
                <head>
                    <script type="application/ld+json">
                    {
                        "@type": "Product",
                        "name": "Example Phone"
                    }
                    </script>
                </head>
            </html>
            """;

        var extractor = CreateExtractor(html);

        var result = await extractor.ExtractAsync(
            "https://example.com/phone");

        Assert.False(result.IsSuccessful);
        Assert.Equal("Example Phone", result.ProductName);
        Assert.Null(result.SellingPrice);
        Assert.NotNull(result.FailureReason);
    }

    // TEST 5: Do not accept zero or negative prices.
    [Theory]
    [InlineData("0")]
    [InlineData("-100")]
    public async Task ExtractAsync_RejectsInvalidPrices(string price)
    {
        var html = $$"""
            <html>
                <head>
                    <script type="application/ld+json">
                    {
                        "@type": "Product",
                        "name": "Example Phone",
                        "offers": {
                            "@type": "Offer",
                            "price": "{{price}}",
                            "priceCurrency": "INR"
                        }
                    }
                    </script>
                </head>
            </html>
            """;

        var extractor = CreateExtractor(html);

        var result = await extractor.ExtractAsync(
            "https://example.com/phone");

        Assert.False(result.IsSuccessful);
        Assert.Null(result.SellingPrice);
    }


    // TEST 6: Extract the visible Croma price when JSON-LD is malformed.
    [Fact]
    public async Task ExtractAsync_ExtractsVisiblePriceWhenJsonLdIsMalformed()
    {
        var html = """
        <html>
            <head>
                <title>Vivo T5X 5G</title>

                <meta property="og:title"
                      content="Vivo T5X 5G" />

                <meta name="sku"
                      content="322101" />

                <script type="application/ld+json">
                    { invalid json data }
                </script>
            </head>

            <body>
                <span
                    class="amount"
                    data-testid="new-price"
                    id="pdp-product-price">
                    ₹30,999
                </span>
            </body>
        </html>
        """;

        var extractor = CreateExtractor(html);

        var result = await extractor.ExtractAsync(
            "https://www.croma.com/example-product");

        Assert.True(result.IsSuccessful);
        Assert.Equal("Vivo T5X 5G", result.ProductName);
        Assert.Equal("322101", result.SKU);
        Assert.Equal(30999m, result.SellingPrice);
        Assert.Equal("INR", result.Currency);
        Assert.Equal("HTML", result.ExtractionMethod);
    }

    /// <summary>
    /// Simulates an HTTP server by returning predefined HTML.
    /// The handler never accesses the internet.
    /// </summary>
    private sealed class FakeHttpMessageHandler : HttpMessageHandler
    {
        private readonly string _html;

        public FakeHttpMessageHandler(string html)
        {
            _html = html;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    _html,
                    Encoding.UTF8,
                    "text/html"),

                RequestMessage = request
            });
        }
    }
}

