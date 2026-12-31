
using Microsoft.Extensions.Logging;
using SocialWebIntelligence.Infrastructure.Collectors.CompetitorPrice;
using SocialWebIntelligence.Infrastructure.Collectors.Websites;
using System.Net;
using System.Net.Http;
using System.Text;
using static SocialWebIntelligence.Tests.GeneralPageCollectionServiceTests;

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
    /// <summary>
    /// Creates an extractor using a fake implementation of the
    /// website content abstraction.
    ///
    /// This isolates product parsing tests from HTTP and Playwright.
    /// </summary>
    private static HtmlProductExtractor CreateExtractor(string html)
    {
        HttpStatusCode statusCode = HttpStatusCode.OK;
        // Use a fake HTTP handler so tests never access external websites.
        var handler = new FakeHttpMessageHandler(html,statusCode);

        // Do not dispose this client here. The extractor uses it after
        // this factory method has returned.
        var httpClient = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(45)
        };

        httpClient.DefaultRequestHeaders.UserAgent.ParseAdd(
            "SocialWebIntelligence/1.0");

        var providerLogger = LoggerFactory
            .Create(builder => { })
            .CreateLogger<HttpClientWebsiteContentProvider>();

        var httpProvider = new HttpClientWebsiteContentProvider(
            httpClient,
            providerLogger);

        var loggercdp = LoggerFactory
           .Create(builder => { })
           .CreateLogger<CdpWebsiteContentProvider>();

        var cdp = new CdpWebsiteContentProvider(loggercdp);

        var playwrightProvider = new PlaywrightWebsiteContentProvider();

        var loggerFactory = LoggerFactory.Create(builder => { });
        var extractorLogger =
            loggerFactory.CreateLogger<HtmlProductExtractor>();


        return new HtmlProductExtractor(
            httpProvider,
            cdp,
            extractorLogger);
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
    /// Verifies that Playwright is not launched when static HTML
    /// already contains a valid product name and selling price.
    /// </summary>
    [Fact]
    public async Task ExtractAsync_DoesNotUsePlaywrightWhenStaticExtractionSucceeds()
    {
        var staticHtml = CreateProductHtml("Static Phone", "15000");
        var browserProvider = new FakePlaywrightProvider(
            CreatePage("Browser Phone", "20000"));

        var extractor = CreateExtractorWithFallback(
            staticHtml, browserProvider);

        var result = await extractor.ExtractAsync(
            "https://example.com/product");

        Assert.True(result.IsSuccessful);
        Assert.Equal("Static Phone", result.ProductName);
        Assert.Equal(15000m, result.SellingPrice);
        Assert.Equal(0, browserProvider.CallCount);
    }

    /// <summary>
    /// Verifies that Playwright is used when static HTML is accessible
    /// but does not contain a valid selling price.
    /// </summary>
    [Fact]
    public async Task ExtractAsync_UsesPlaywrightWhenStaticPriceIsMissing()
    {
        var staticHtml = CreateProductHtml("Example Phone", null);
        var browserProvider = new FakePlaywrightProvider(
            CreatePage("Example Phone", "18000"));

        var extractor = CreateExtractorWithFallback(
            staticHtml, browserProvider);

        var result = await extractor.ExtractAsync(
            "https://example.com/product");

        Assert.True(result.IsSuccessful);
        Assert.Equal("Example Phone", result.ProductName);
        Assert.Equal(18000m, result.SellingPrice);
        Assert.Equal(1, browserProvider.CallCount);
    }

    /// <summary>
    /// Verifies that a failed browser extraction does not replace
    /// the original static extraction result with incomplete data.
    /// </summary>
    [Fact]
    public async Task ExtractAsync_PreservesStaticResultWhenBrowserExtractionIsIncomplete()
    {
        var staticHtml = CreateProductHtml("Example Phone", null);
        var browserProvider = new FakePlaywrightProvider(
            CreatePage("Browser Phone", null));

        var extractor = CreateExtractorWithFallback(
            staticHtml, browserProvider);

        var result = await extractor.ExtractAsync(
            "https://example.com/product");

        Assert.False(result.IsSuccessful);
        Assert.Equal("Example Phone", result.ProductName);
        Assert.Null(result.SellingPrice);
        Assert.Equal(1, browserProvider.CallCount);
    }

    /// <summary>
    /// Verifies that a browser exception does not discard the
    /// original static extraction result.
    /// </summary>
    [Fact]
    public async Task ExtractAsync_PreservesStaticResultWhenPlaywrightThrows()
    {
        var staticHtml = CreateProductHtml("Example Phone", null);
        var browserProvider = new FakePlaywrightProvider(
            new InvalidOperationException("Browser launch failed."));

        var extractor = CreateExtractorWithFallback(
            staticHtml, browserProvider);

        var result = await extractor.ExtractAsync(
            "https://example.com/product");

        Assert.False(result.IsSuccessful);
        Assert.Equal("Example Phone", result.ProductName);
        Assert.Null(result.SellingPrice);
        Assert.Equal(1, browserProvider.CallCount);
    }

    /// <summary>
    /// Verifies that an HTTP 403 response does not trigger browser fallback.
    /// A forbidden response is an access restriction, not missing JavaScript.
    /// </summary>
    [Fact]
    public async Task ExtractAsync_DoesNotUsePlaywrightForForbiddenResponse()
    {
        var browserProvider = new FakePlaywrightProvider(
            CreatePage("Browser Phone", "18000"));

        var extractor = CreateExtractorWithFallback(
            "<html></html>",
            browserProvider,
            HttpStatusCode.Forbidden);

        var result = await extractor.ExtractAsync(
            "https://example.com/product");

        Assert.False(result.IsSuccessful);
        Assert.Equal(0, browserProvider.CallCount);
    }

    /// <summary>
    /// Verifies that HTTP 429 does not trigger browser fallback.
    /// The website is rate-limiting requests, so launching a browser
    /// would not be an appropriate retry strategy.
    /// </summary>
    [Fact]
    public async Task ExtractAsync_DoesNotUsePlaywrightForRateLimitedResponse()
    {
        var browserProvider = new FakePlaywrightProvider(
            CreatePage("Browser Phone", "18000"));

        var extractor = CreateExtractorWithFallback(
            "<html></html>",
            browserProvider,
            HttpStatusCode.TooManyRequests);

        var result = await extractor.ExtractAsync(
            "https://example.com/product");

        Assert.False(result.IsSuccessful);
        Assert.Equal(0, browserProvider.CallCount);
    }

    /// <summary>
    /// Verifies that cancellation is propagated instead of being
    /// converted into an ordinary product extraction failure.
    /// </summary>
    [Fact]
    public async Task ExtractAsync_PropagatesCancellation()
    {
        var browserProvider = new FakePlaywrightProvider(
            CreatePage("Browser Phone", "18000"));

        var extractor = CreateExtractorWithFallback(
            "<html></html>",
            browserProvider);

        using var cancellationSource = new CancellationTokenSource();
        await cancellationSource.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => extractor.ExtractAsync(
                "https://example.com/product",
                cancellationSource.Token));

        Assert.Equal(0, browserProvider.CallCount);
    }


    /// <summary>
    /// Simulates an HTTP server by returning predefined HTML.
    /// The handler never accesses the internet.
    /// </summary>
    /// <summary>
    /// Provides predefined website content for unit tests.
    ///
    /// This avoids real HTTP requests and browser initialization,
    /// allowing tests to focus exclusively on product extraction.
    /// </summary>
    /// <summary>
    /// Returns predefined HTML instead of making real network requests.
    /// This keeps product extraction tests deterministic.
    /// </summary>
    /// 


    /// <summary>
    /// Creates an extractor with a fake HTTP response and a fake
    /// Playwright provider. No real website or browser is required.
    /// </summary>
    private static HtmlProductExtractor CreateExtractorWithFallback(
        string staticHtml,
        IPlaywrightWebsiteContentProvider browserProvider,
        HttpStatusCode statusCode = HttpStatusCode.OK)
    {
        // The HTTP handler supplies the static HTML to the real HTTP provider.
        var handler = new FakeHttpMessageHandler(
            staticHtml,
            statusCode);

        var httpClient = new HttpClient(handler);

        var providerLogger = LoggerFactory
            .Create(builder => { })
            .CreateLogger<HttpClientWebsiteContentProvider>();

        var httpProvider = new HttpClientWebsiteContentProvider(
            httpClient,
            providerLogger);

        var loggercdp = LoggerFactory
          .Create(builder => { })
          .CreateLogger<CdpWebsiteContentProvider>();

        var cdp = new CdpWebsiteContentProvider(loggercdp);

        // The fake browser provider lets the test control fallback behaviour.
        using var loggerFactory = LoggerFactory.Create(builder => { });

        var extractorLogger =
            loggerFactory.CreateLogger<HtmlProductExtractor>();

        return new HtmlProductExtractor(
            httpProvider,
            cdp,
            extractorLogger);
    }


    /// <summary>
    /// Integration test using the real Playwright browser.
    ///
    /// The initial HTTP response contains the product name but no price.
    /// The local website inserts the price using JavaScript after page load.
    /// Playwright must render the page and extract the dynamically inserted price.
    /// </summary>
    [Fact]
    public async Task ExtractAsync_ExtractsDynamicallyLoadedPriceUsingRealPlaywright()
    {
        // Arrange: This is the initial HTML returned by the normal HTTP request.
        // It deliberately contains no price because JavaScript has not executed.
        var initialHtml = """
        <!DOCTYPE html>
        <html lang="en">
        <head>
            <meta charset="UTF-8">
            <title>Dynamic Product Test - Smartphone</title>
        </head>
        <body>
            <main>
                <h1 id="product-title">Test Smartphone X1</h1>
                <p>Brand: TestTech</p>
                <p>Model: X1-2026</p>
                <div id="product-price"></div>
                <div id="product-availability"></div>
            </main>
        </body>
        </html>
        """;

        // Use the actual Playwright provider instead of the fake provider.
        var playwrightProvider = new PlaywrightWebsiteContentProvider();

        // The HTTP provider receives the initial HTML from our fake handler.
        // Playwright independently opens the real local test website.
        var extractor = CreateExtractorWithFallback(
            initialHtml,
            playwrightProvider);

        const string productUrl =
            "http://localhost:8000/product-dynamic.html";

        // Act: Static extraction should find the product name but not its price.
        // The extractor should then launch Playwright to render the page.
        var result = await extractor.ExtractAsync(productUrl);

        // Assert: The dynamically inserted price should now be available.
        Assert.True(
            result.IsSuccessful,
            $"Extraction failed: {result.FailureReason}");

        Assert.Equal("Test Smartphone X1", result.ProductName);
        Assert.Equal(24999m, result.SellingPrice);
        Assert.Equal("INR", result.Currency);
    }


    /// <summary>
    /// Generates simple product HTML for testing.
    /// When price is null, the product name is present but no valid
    /// selling price is available.
    /// </summary>
    private static string CreateProductHtml(
        string productName,
        string? price)
    {
        var priceMetadata = price == null
            ? string.Empty
            : $"<meta property=\"product:price:amount\" content=\"{price}\" />";

        return $"""
        <html>
            <head>
                <title>{productName}</title>
                <meta property="og:title" content="{productName}" />
                {priceMetadata}
                <meta property="product:price:currency" content="INR" />
            </head>
            <body></body>
        </html>
        """;
    }

    /// <summary>
    /// Creates a WebsitePageContent instance representing a successful
    /// browser-rendered product page.
    /// </summary>
    private static WebsitePageContent CreatePage(
        string productName,
        string? price)
    {
        return new WebsitePageContent(
            CreateProductHtml(productName, price),
            (int)HttpStatusCode.OK,
            "https://example.com/product");
    }



    /// <summary>
    /// Returns a predefined HTTP response without accessing the internet.
    /// This allows tests to simulate both successful and unsuccessful
    /// website responses.
    /// </summary>
    private sealed class FakeHttpMessageHandler : HttpMessageHandler
    {
        private readonly string _html;
        private readonly HttpStatusCode _statusCode;

        public FakeHttpMessageHandler(
            string html,
            HttpStatusCode statusCode)
        {
            _html = html;
            _statusCode = statusCode;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(new HttpResponseMessage(_statusCode)
            {
                RequestMessage = request,
                Content = new StringContent(
                    _html,
                    Encoding.UTF8,
                    "text/html")
            });
        }
    }

    /// <summary>
    /// Simulates the Playwright provider.
    ///
    /// It can return rendered HTML or throw an exception, allowing
    /// fallback behaviour to be tested without launching Chromium.
    /// </summary>
    private sealed class FakePlaywrightProvider
        : IPlaywrightWebsiteContentProvider
    {
        private readonly WebsitePageContent? _content;
        private readonly Exception? _exception;

        public int CallCount { get; private set; }

        public FakePlaywrightProvider(WebsitePageContent content)
        {
            _content = content;
        }

        public FakePlaywrightProvider(Exception exception)
        {
            _exception = exception;
        }

        public Task<WebsitePageContent> GetPageAsync(
            string url,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            CallCount++;

            if (_exception != null)
                throw _exception;

            return Task.FromResult(_content!);
        }
    }

}

