
using HtmlAgilityPack;
using Microsoft.Extensions.Logging;
using SocialWebIntelligence.Core.DTOs;
using SocialWebIntelligence.Infrastructure.Collectors.Websites;
using System.Globalization;
using System.Text.Json;
using System.Diagnostics;
using System.Net;
using System.Net.Http;

namespace SocialWebIntelligence.Infrastructure.Collectors.CompetitorPrice;

/// <summary>
/// Extracts basic product information from static HTML pages.
///
/// This is the first extraction layer for Competitor Price Intelligence.
/// It reuses the existing HttpClient provider and HtmlAgilityPack.
///
/// JSON-LD support and Playwright fallback will be implemented separately.
/// </summary>
public sealed class HtmlProductExtractor
{
    ////private readonly HttpClientWebsiteContentProvider _httpProviderhybrid;
    //private readonly ILogger<HtmlProductExtractor> _logger;

    //// Use the acquisition abstraction so product collection can use
    //// either static HTTP HTML or the permitted Playwright fallback.
    //private readonly IWebsiteContentProvider _httpProvider;

    private readonly ILogger<HtmlProductExtractor> _logger;

    // Retrieves the initial static HTML.
    private readonly HttpClientWebsiteContentProvider _httpProvider;

    // Retrieves browser-rendered HTML when static extraction is incomplete.
    //private readonly PlaywrightWebsiteContentProvider _playwrightProvider;

    // Retrieves browser-rendered HTML when static extraction is incomplete.
    //private readonly IPlaywrightWebsiteContentProvider _playwrightProvider;

    // Connects to the already-running Chrome instance through CDP.
    // This is used only when HTTP collection fails or extraction is incomplete.
    private readonly CdpWebsiteContentProvider _cdpProvider;

    /// <summary>
    /// Initializes the extractor with the existing HTTP content provider
    /// and a logger for recording extraction activity.
    /// </summary>
    //public HtmlProductExtractor(
    //     IWebsiteContentProvider httpProvider,
    //    //HttpClientWebsiteContentProvider httpProviderhybrid,
    //    ILogger<HtmlProductExtractor> logger)
    //{
    //    _httpProvider = httpProvider;
    //    _logger = logger;
    //    //_httpProviderhybrid = httpProviderhybrid;
    //}

    /// <summary>
    /// Initializes the extractor with separate HTTP and browser providers.
    /// </summary>
    //public HtmlProductExtractor(
    //    HttpClientWebsiteContentProvider httpProvider,
    //    //PlaywrightWebsiteContentProvider playwrightProvider,
    //    IPlaywrightWebsiteContentProvider playwrightProvider,
    //    ILogger<HtmlProductExtractor> logger)
    //{
    //    _httpProvider = httpProvider;
    //    _playwrightProvider = playwrightProvider;
    //    _logger = logger;
    //}

    /// <summary>
    /// Initializes the product extractor with its collection providers.
    ///
    /// HttpClient is used for the initial request. CDP is the fallback
    /// mechanism for eligible failures or incomplete product information.
    /// </summary>
    public HtmlProductExtractor(
        HttpClientWebsiteContentProvider httpProvider,
        CdpWebsiteContentProvider cdpProvider,
        ILogger<HtmlProductExtractor> logger)
    {
        _httpProvider = httpProvider;
        _cdpProvider = cdpProvider;
        _logger = logger;
    }


    /// <summary>
    /// Coordinates product-page collection and extraction.
    ///
    /// Collection strategy:
    /// 1. Attempt to retrieve static HTML using HttpClient.
    /// 2. Extract product information from the returned HTML.
    /// 3. If HTTP fails for an eligible reason, or extraction is incomplete,
    ///    attempt collection through the existing Chrome browser using CDP.
    /// 4. Process both HTML sources through the same extraction parser.
    ///
    /// HTTP 404 and 429 are deliberately excluded from CDP fallback.
    /// A missing resource cannot normally be fixed by changing the browser,
    /// and retrying a rate-limited website may worsen the restriction.
    /// </summary>
    public async Task<ProductExtractionResult> ExtractAsync(
        string productUrl,
        CancellationToken cancellationToken = default)
    {
        // Measure the complete operation, including HTTP and CDP collection.
        var stopwatch = Stopwatch.StartNew();

        // Preserve information from the initial HTTP attempt.
        int? initialHttpStatusCode = null;
        int? finalHttpStatusCode = null;
        string? finalUrl = null;

        // Track which collection providers were actually attempted.
        bool httpAttempted = false;
        bool cdpAttempted = false;

        // Keep the initial extraction result so a failed CDP attempt
        // does not discard any useful information already extracted.
        var result = new ProductExtractionResult
        {
            ExtractionMethod = "HTML",
            CollectionMethod = "HttpClient",
            Availability = "Unknown"
        };

        Exception? httpException = null;

        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            // ---------------------------------------------------------
            // STEP 1: Attempt lightweight HTTP collection.
            // ---------------------------------------------------------

            httpAttempted = true;

            try
            {
                var page = await _httpProvider.GetPageAsync(
                    productUrl,
                    cancellationToken);

                initialHttpStatusCode = page.StatusCode;
                finalHttpStatusCode = page.StatusCode;
                finalUrl = page.FinalUrl;

                // Parse the static HTML using the existing parser.
                result = ExtractFromHtml(page.Html);

                result.CollectionMethod = "HttpClient";

                _logger.LogInformation(
                    "HTTP product collection completed for {Url}. " +
                    "Status: {StatusCode}, Extraction successful: {Success}.",
                    productUrl,
                    page.StatusCode,
                    result.IsSuccessful);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                // Caller-requested cancellation must never trigger CDP fallback.
                throw;
            }
            catch (Exception ex)
            {
                // Preserve the HTTP failure so we can decide whether
                // a browser-based fallback is appropriate.
                httpException = ex;

                if (ex is HttpRequestException requestException1 &&
                    requestException1.StatusCode.HasValue)
                {
                    initialHttpStatusCode =
                        (int)requestException1.StatusCode.Value;

                    finalHttpStatusCode = initialHttpStatusCode;
                }

                _logger.LogWarning(
                    ex,
                    "HTTP collection failed for {Url}. " +
                    "Checking whether CDP fallback is appropriate.",
                    productUrl);

                result.IsSuccessful = false;
                result.FailureReason = ex.Message;
            }

            // ---------------------------------------------------------
            // STEP 2: Determine whether CDP fallback is required.
            // ---------------------------------------------------------

            bool extractionIncomplete = !result.IsSuccessful;

            // If HTTP threw an exception, classify the failure.
            // If HTTP returned a page but product extraction failed,
            // browser-rendered HTML may contain the missing information.
            bool eligibleHttpFailure =
                IsEligibleForCdpFallback(httpException);

            bool shouldUseCdp =
                extractionIncomplete &&
                (eligibleHttpFailure ||
                 (httpException == null &&
                  finalHttpStatusCode >= 200 &&
                  finalHttpStatusCode < 300));

            // ---------------------------------------------------------
            // STEP 3: Collect through the existing Chrome browser.
            // ---------------------------------------------------------

            if (shouldUseCdp)
            {
                cancellationToken.ThrowIfCancellationRequested();

                cdpAttempted = true;

                _logger.LogInformation(
                    "Starting CDP fallback for {Url}. " +
                    "Initial HTTP status: {StatusCode}.",
                    productUrl,
                    initialHttpStatusCode);

                try
                {
                    var browserPage = await _cdpProvider.GetPageAsync(
                        productUrl,
                        cancellationToken);

                    cancellationToken.ThrowIfCancellationRequested();

                    // Preserve the final browser response information.
                    finalHttpStatusCode = browserPage.StatusCode;
                    finalUrl = browserPage.FinalUrl;

                    // Reuse the existing HTML parser.
                    var browserResult = ExtractFromHtml(browserPage.Html);

                    if (browserResult.IsSuccessful)
                    {
                        // Use browser extraction only when it produces
                        // the minimum valid product information.
                        result = browserResult;

                        _logger.LogInformation(
                            "CDP fallback successfully extracted product " +
                            "information from {Url}.",
                            productUrl);
                    }
                    else
                    {
                        // Do not discard potentially useful information
                        // from the initial HTTP extraction.
                        _logger.LogWarning(
                            "CDP returned HTML but did not produce valid " +
                            "product information for {Url}.",
                            productUrl);
                    }
                }
                catch (OperationCanceledException)
                    when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception cdpException)
                {
                    // Preserve the initial HTTP result and its failure details.
                    // A CDP connection failure should not hide the original error.
                    _logger.LogWarning(
                        cdpException,
                        "CDP fallback failed for {Url}. " +
                        "Preserving the initial extraction result.",
                        productUrl);

                    if (string.IsNullOrWhiteSpace(result.FailureReason))
                    {
                        result.FailureReason = cdpException.Message;
                    }
                }
            }

            // ---------------------------------------------------------
            // STEP 4: Finalize the extraction result.
            // ---------------------------------------------------------

            // Revalidate the final product data.
            result.IsSuccessful =
                !string.IsNullOrWhiteSpace(result.ProductName) &&
                result.SellingPrice.HasValue &&
                result.SellingPrice.Value > 0;

            result.FailureReason = result.IsSuccessful
                ? null
                : result.FailureReason ??
                  "Product name or valid selling price was not found.";

            // Record the actual collection path.
            result.CollectionMethod = cdpAttempted
                ? "HttpClient+CDP"
                : "HttpClient";

            // Preserve both the initial HTTP status and the final
            // response status. These may differ when CDP is attempted.
            result.InitialHttpStatusCode = initialHttpStatusCode;
            result.HttpStatusCode = finalHttpStatusCode;
            result.FinalUrl = finalUrl;

            // Accessibility describes the final collection response,
            // not whether product extraction succeeded.
            result.AccessibilityStatus = finalHttpStatusCode.HasValue
                ? GetAccessibilityStatus(
                    (HttpStatusCode)finalHttpStatusCode.Value,
                    null)
                : GetAccessibilityStatus(
                    httpException is HttpRequestException requestException
                        ? requestException.StatusCode
                        : null,
                    httpException);

            stopwatch.Stop();

            result.ResponseTimeMs = stopwatch.ElapsedMilliseconds;
            result.ExtractedAt = DateTime.UtcNow;

            _logger.LogInformation(
                "Product extraction completed for {Url}. " +
                "Success: {Success}, Collection: {CollectionMethod}, " +
                "Extraction: {ExtractionMethod}, Duration: {DurationMs}ms.",
                productUrl,
                result.IsSuccessful,
                result.CollectionMethod,
                result.ExtractionMethod,
                result.ResponseTimeMs);

            return result;
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            // Do not convert caller-requested cancellation into a failed result.
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Unexpected product extraction failure for {Url}.",
                productUrl);

            stopwatch.Stop();

            return new ProductExtractionResult
            {
                IsSuccessful = false,
                ExtractionMethod = "HTML",
                CollectionMethod = cdpAttempted
                    ? "HttpClient+CDP"
                    : "HttpClient",
                InitialHttpStatusCode = initialHttpStatusCode,
                HttpStatusCode = finalHttpStatusCode,
                FinalUrl = finalUrl,
                FailureReason = ex.Message,
                AccessibilityStatus = GetAccessibilityStatus(
                    ex is HttpRequestException requestException
                        ? requestException.StatusCode
                        : null,
                    ex),
                ResponseTimeMs = stopwatch.ElapsedMilliseconds,
                ExtractedAt = DateTime.UtcNow
            };
        }
    }

    /// <summary>
    /// Determines whether a failed HTTP collection should trigger CDP.
    ///
    /// CDP is attempted for:
    /// - HTTP 401 and 403 access restrictions.
    /// - HTTP 5xx server errors.
    /// - Connection failures.
    /// - HTTP timeouts.
    ///
    /// HTTP 404 and 429 are intentionally excluded.
    /// </summary>
    private static bool IsEligibleForCdpFallback(Exception? exception)
    {
        if (exception == null)
            return false;

        if (exception is HttpRequestException httpException)
        {
            // Connection failures have no HTTP response status.
            if (!httpException.StatusCode.HasValue)
                return true;

            var statusCode = (int)httpException.StatusCode.Value;

            return statusCode == 401 ||
                   statusCode == 403 ||
                   statusCode >= 500;
        }

        // HttpClient timeout normally appears as TaskCanceledException,
        // which derives from OperationCanceledException.
        // Caller cancellation is handled separately before this method.
        return exception is OperationCanceledException;
    }




    /// <summary>
    /// Classifies a failed HTTP collection attempt.
    /// This describes website accessibility, not product extraction success.
    /// </summary>
    private static string GetAccessibilityStatus(
        HttpStatusCode? statusCode,
        Exception? exception)
    {
        // An HTTP client timeout does not necessarily produce an HTTP status.
        if (exception is OperationCanceledException)
            return "Timeout";

        if (!statusCode.HasValue)
        {
            return exception is HttpRequestException
                ? "ConnectionFailed"
                : "CollectionError";
        }

        // Any successful HTTP response means the website was accessible.
        int numericStatusCode = (int)statusCode.Value;

        if (numericStatusCode >= 200 && numericStatusCode < 300)
            return "Accessible";

        return statusCode.Value switch
        {
            HttpStatusCode.Unauthorized => "AccessDenied",
            HttpStatusCode.Forbidden => "AccessDenied",
            HttpStatusCode.NotFound => "NotFound",
            HttpStatusCode.RequestTimeout => "Timeout",
            HttpStatusCode.TooManyRequests => "RateLimited",

            _ when numericStatusCode >= 500 => "ServerError",

            _ => "HttpError"
        };
    }


    /// <summary>
    /// Extracts product information from supplied HTML.
    /// This method does not perform network requests, so the same
    /// extraction logic can process static and browser-rendered HTML.
    /// </summary>
    private static ProductExtractionResult ExtractFromHtml(string html)
    {
        var document = new HtmlDocument();
        document.LoadHtml(html);

        // First attempt: extract structured product information from JSON-LD.
        var result = ExtractFromJsonLd(document);

        // Second attempt: fill missing fields using HTML metadata.
        // Second attempt: retrieve the product name from HTML metadata.
        result.ProductName ??= GetMetadataValue(
            document, "og:title", "product:name");

        // Third attempt: retrieve the actual product heading.
        // Product pages commonly use H1 for the visible product name,
        // while the document title may contain generic website text.
        if (string.IsNullOrWhiteSpace(result.ProductName))
        {
            result.ProductName = document.DocumentNode
                .SelectSingleNode("//h1")
                ?.InnerText;

            result.ProductName = string.IsNullOrWhiteSpace(result.ProductName)
                ? null
                : HtmlEntity.DeEntitize(result.ProductName).Trim();
        }

        result.Brand ??= GetMetadataValue(
            document, "product:brand", "brand");

        result.SKU ??= GetMetadataValue(
            document, "product:retailer_item_id", "sku");

        result.SellingPrice ??= GetPrice(
            document, "product:price:amount", "og:price:amount", "price");

        // Third attempt: retrieve the visible product price.
        if (!result.SellingPrice.HasValue)
        {
            var visiblePriceText = GetVisiblePriceText(document);
            var visiblePrice = ParsePriceText(visiblePriceText);

            if (visiblePrice.HasValue)
            {
                result.SellingPrice = visiblePrice;
                result.ExtractionMethod = "HTML";
            }

            if (result.Currency == null &&
                visiblePriceText?.Contains('₹') == true)
            {
                result.Currency = "INR";
            }
        }

        result.Currency ??= GetMetadataValue(
            document, "product:price:currency", "og:price:currency");

        result.Availability = result.Availability == "Unknown"
            ? GetAvailability(document)
            : result.Availability;

        // Use the document title as the final product-name fallback.
        // Final fallback: use the HTML document title only when
        // structured data, metadata and product heading are unavailable.
        if (string.IsNullOrWhiteSpace(result.ProductName))
        {
            result.ProductName = document.DocumentNode
                .SelectSingleNode("//title")
                ?.InnerText;

            result.ProductName = string.IsNullOrWhiteSpace(result.ProductName)
                ? null
                : HtmlEntity.DeEntitize(result.ProductName).Trim();
        }

        // A successful extraction requires both a name and a positive price.
        result.IsSuccessful =
            !string.IsNullOrWhiteSpace(result.ProductName) &&
            result.SellingPrice.HasValue &&
            result.SellingPrice.Value > 0;

        result.FailureReason = result.IsSuccessful
            ? null
            : "Product name or valid selling price was not found.";

        return result;
    }

    /// <summary>
    /// Extracts product information from JSON-LD structured data.
    ///
    /// E-commerce websites commonly use Schema.org Product and Offer
    /// objects to describe products, prices and availability.
    ///
    /// The method supports Product, Offer, AggregateOffer and @graph.
    /// </summary>
    private static ProductExtractionResult ExtractFromJsonLd(
        HtmlDocument document)
    {
        var result = new ProductExtractionResult
        {
            ExtractionMethod = "JSON-LD",
            Availability = "Unknown"
        };

        // Locate every JSON-LD script on the page.
        var scripts = document.DocumentNode.SelectNodes(
            "//script[@type='application/ld+json']");

        if (scripts == null)
            return result;

        foreach (var script in scripts)
        {
            try
            {
                var json = script.InnerHtml.Trim();

                if (string.IsNullOrWhiteSpace(json))
                    continue;

                using var jsonDocument = JsonDocument.Parse(json);

                // A JSON-LD document can contain an object, an array,
                // or an object containing an @graph array.
                var product = FindProduct(jsonDocument.RootElement);

                if (product.ValueKind == JsonValueKind.Undefined)
                    continue;

                result.ProductName ??= GetJsonString(
                    product, "name");

                result.Brand ??= GetJsonString(
                    product, "brand", "name");

                result.SKU ??= GetJsonString(
                    product, "sku");

                result.Model ??= GetJsonString(
                    product, "model");

                // Offers can contain a single Offer or an AggregateOffer.
                var offers = GetJsonProperty(product, "offers");

                if (offers.ValueKind == JsonValueKind.Array)
                {
                    offers = offers.EnumerateArray().FirstOrDefault();
                }

                if (offers.ValueKind == JsonValueKind.Object)
                {
                    result.SellingPrice ??= GetJsonDecimal(
                        offers, "price", "lowPrice");

                    result.RegularPrice ??= GetJsonDecimal(
                        offers, "highPrice");

                    result.Currency ??= GetJsonString(
                        offers, "priceCurrency");

                    var availability = GetJsonString(
                        offers, "availability");

                    if (!string.IsNullOrWhiteSpace(availability))
                    {
                        result.Availability =
                            GetAvailabilityFromJson(availability);
                    }
                }

                // Return as soon as a Product object is found.
                // Remaining missing fields can be filled from HTML metadata.
                if (!string.IsNullOrWhiteSpace(result.ProductName))
                    return result;
            }
            catch (JsonException)
            {
                // Some websites contain malformed JSON-LD.
                // Ignore that script and try the next one.
                continue;
            }
        }

        return result;
    }

    /// <summary>
    /// Finds a Schema.org Product object in a JSON-LD document.
    /// Supports arrays and nested @graph structures.
    /// </summary>
    private static JsonElement FindProduct(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                var product = FindProduct(item);

                if (product.ValueKind != JsonValueKind.Undefined)
                    return product;
            }
        }

        if (element.ValueKind != JsonValueKind.Object)
            return default;

        var type = GetJsonProperty(element, "@type");

        bool isProduct =
            type.ValueKind == JsonValueKind.String &&
            type.GetString() == "Product";

        if (type.ValueKind == JsonValueKind.Array)
        {
            isProduct = type.EnumerateArray().Any(
                item => item.ValueKind == JsonValueKind.String &&
                        item.GetString() == "Product");
        }

        if (isProduct)
            return element;

        // Search inside @graph when the document uses a graph structure.
        var graph = GetJsonProperty(element, "@graph");

        if (graph.ValueKind != JsonValueKind.Undefined)
            return FindProduct(graph);

        return default;
    }

    /// <summary>
    /// Reads a JSON property without depending on property-name casing.
    /// </summary>
    private static JsonElement GetJsonProperty(
        JsonElement element,
        string propertyName)
    {
        if (element.ValueKind != JsonValueKind.Object)
            return default;

        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(
                property.Name,
                propertyName,
                StringComparison.OrdinalIgnoreCase))
            {
                return property.Value;
            }
        }

        return default;
    }

    /// <summary>
    /// Reads a string property. Also supports nested objects such as
    /// brand: { "@type": "Brand", "name": "Vivo" }.
    /// </summary>
    private static string? GetJsonString(
        JsonElement element,
        string propertyName,
        string? nestedProperty = null)
    {
        var value = GetJsonProperty(element, propertyName);

        if (value.ValueKind == JsonValueKind.String)
            return value.GetString()?.Trim();

        if (value.ValueKind == JsonValueKind.Number)
            return value.ToString();

        if (nestedProperty != null &&
            value.ValueKind == JsonValueKind.Object)
        {
            return GetJsonString(value, nestedProperty);
        }

        return null;
    }

    /// <summary>
    /// Reads the visible selling price from the known Croma product-price
    /// element. This is a fallback for pages where structured metadata
    /// does not contain a usable selling price.
    /// </summary>
    private static string? GetVisiblePriceText(HtmlDocument document)
    {
        var priceNode = document.DocumentNode.SelectSingleNode(
            "//span[@id='pdp-product-price' and @data-testid='new-price']");

        // Fall back to the local dynamic-price test selector.
        priceNode ??= document.DocumentNode.SelectSingleNode(
            "//*[@id='product-price']");

        if (priceNode == null)
            return null;

        return HtmlEntity.DeEntitize(priceNode.InnerText).Trim();
    }

    /// <summary>
    /// Converts a displayed price such as ₹30,999 into a decimal value.
    /// Currency symbols and thousands separators are removed before parsing.
    /// </summary>
    /// <summary>
    /// Converts displayed product prices into decimal values.
    ///
    /// Supports currency symbols, thousands separators and common
    /// HTML-encoded or imperfectly rendered currency prefixes.
    /// </summary>
    private static decimal? ParsePriceText(string? priceText)
    {
        if (string.IsNullOrWhiteSpace(priceText))
            return null;

        // Decode HTML entities and normalize whitespace.
        var normalizedText = HtmlEntity.DeEntitize(priceText).Trim();

        // Extract the numeric portion of the displayed price.
        // Examples:
        // ₹24,999  -> 24999
        // $1,299.50 -> 1299.50
        // ?24,999  -> 24999
        var match = System.Text.RegularExpressions.Regex.Match(
            normalizedText,
            @"\d[\d,]*(?:\.\d{1,2})?");

        if (!match.Success)
            return null;

        var normalizedPrice = match.Value.Replace(",", string.Empty);

        if (decimal.TryParse(
            normalizedPrice,
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            out var price) && price > 0)
        {
            return price;
        }

        return null;
    }

    /// <summary>
    /// Reads a decimal price from a JSON number or numeric string.
    /// </summary>
    private static decimal? GetJsonDecimal(
        JsonElement element,
        params string[] propertyNames)
    {
        foreach (var propertyName in propertyNames)
        {
            var value = GetJsonProperty(element, propertyName);

            if (value.ValueKind == JsonValueKind.Number &&
                value.TryGetDecimal(out var number) &&
                number > 0)
            {
                return number;
            }

            if (value.ValueKind == JsonValueKind.String &&
                decimal.TryParse(
                    value.GetString(),
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture,
                    out number) &&
                number > 0)
            {
                return number;
            }
        }

        return null;
    }

    /// <summary>
    /// Converts Schema.org availability URLs into the application's
    /// standard availability values.
    /// </summary>
    private static string GetAvailabilityFromJson(string availability)
    {
        var value = availability.ToLowerInvariant();

        if (value.Contains("instock"))
            return "InStock";

        if (value.Contains("outofstock") ||
            value.Contains("soldout"))
            return "OutOfStock";

        if (value.Contains("preorder"))
            return "PreOrder";

        return "Unknown";
    }


    /// <summary>
    /// Reads metadata from either the HTML name or property attribute.
    /// Websites use different conventions for product metadata.
    /// </summary>
    private static string? GetMetadataValue(
        HtmlDocument document,
        params string[] metadataNames)
    {
        foreach (var metadataName in metadataNames)
        {
            var node = document.DocumentNode.SelectSingleNode(
                $"//meta[@property='{metadataName}' or @name='{metadataName}']");

            var value = node?.GetAttributeValue("content", null);

            if (!string.IsNullOrWhiteSpace(value))
            {
                return HtmlEntity.DeEntitize(value).Trim();
            }
        }

        return null;
    }

    /// <summary>
    /// Extracts a numeric price from common HTML metadata.
    /// InvariantCulture ensures consistent decimal parsing.
    /// </summary>
    private static decimal? GetPrice(
        HtmlDocument document,
        params string[] metadataNames)
    {
        var priceText = GetMetadataValue(document, metadataNames);

        if (string.IsNullOrWhiteSpace(priceText))
            return null;

        // Remove common currency symbols and thousands separators.
        var normalizedPrice = priceText
            .Replace(",", string.Empty)
            .Replace("₹", string.Empty)
            .Replace("$", string.Empty)
            .Trim();

        if (decimal.TryParse(
            normalizedPrice,
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            out var price) && price > 0)
        {
            return price;
        }

        return null;
    }

    /// <summary>
    /// Extracts basic stock availability when exposed as HTML metadata.
    /// Returns Unknown when the website does not provide this information.
    /// </summary>
    private static string GetAvailability(HtmlDocument document)
    {
        // First check structured HTML metadata.
        var availability = GetMetadataValue(
            document,
            "product:availability",
            "availability");

        // Fall back to commonly used visible availability elements.
        if (string.IsNullOrWhiteSpace(availability))
        {
            availability = document.DocumentNode
                .SelectSingleNode("//*[@id='product-availability']")
                ?.InnerText;
        }

        if (string.IsNullOrWhiteSpace(availability))
            return "Unknown";

        var value = availability.ToLowerInvariant();

        if (value.Contains("instock") || value.Contains("in stock"))
            return "InStock";

        if (value.Contains("outofstock") ||
            value.Contains("out of stock") ||
            value.Contains("sold out"))
            return "OutOfStock";

        if (value.Contains("preorder") ||
            value.Contains("pre-order"))
            return "PreOrder";

        return "Unknown";
    }
}
