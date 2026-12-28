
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
    private readonly IPlaywrightWebsiteContentProvider _playwrightProvider;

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
    public HtmlProductExtractor(
        HttpClientWebsiteContentProvider httpProvider,
        //PlaywrightWebsiteContentProvider playwrightProvider,
        IPlaywrightWebsiteContentProvider playwrightProvider,
        ILogger<HtmlProductExtractor> logger)
    {
        _httpProvider = httpProvider;
        _playwrightProvider = playwrightProvider;
        _logger = logger;
    }

    /// <summary>
    /// Downloads a product page and extracts basic product information
    /// from commonly used HTML metadata.
    /// </summary>

    /// <summary>
    /// Coordinates product-page collection and extraction.
    ///
    /// The HTTP provider is always attempted first because downloading static
    /// HTML is generally faster and consumes fewer resources than launching
    /// a browser. Playwright is used only when the page is accessible but
    /// the static HTML does not contain enough product information.
    ///
    /// Both static and browser-rendered HTML are processed by ExtractFromHtml()
    /// so that product extraction logic remains in one place.
    /// </summary>
    public async Task<ProductExtractionResult> ExtractAsync(
        string productUrl,
        CancellationToken cancellationToken = default)
    {
        // Measure the complete operation, including any Playwright fallback.
        var stopwatch = Stopwatch.StartNew();

        // Keep the initial HTTP response information for diagnostics.
        int? responseStatusCode = null;
        string? finalUrl = null;
        bool pageRetrieved = false;

        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            // ---------------------------------------------------------
            // STEP 1: Retrieve the page using the lightweight HTTP client.
            // ---------------------------------------------------------

            // Static HTML is preferred because it avoids browser startup
            // overhead and is sufficient for many product websites.
            var page = await _httpProvider.GetPageAsync(
                productUrl,
                cancellationToken);

            // Save the response metadata before attempting extraction.
            responseStatusCode = page.StatusCode;
            finalUrl = page.FinalUrl;
            pageRetrieved = true;

            // ---------------------------------------------------------
            // STEP 2: Extract product information from static HTML.
            // ---------------------------------------------------------

            // ExtractFromHtml handles JSON-LD, metadata, visible prices,
            // product names, SKU, brand, currency and availability.
            var result = ExtractFromHtml(page.Html);

            // ---------------------------------------------------------
            // STEP 3: Decide whether browser fallback is appropriate.
            // ---------------------------------------------------------

            // A browser fallback is useful when the server successfully
            // returns a page but important product information is missing.
            //
            // Do not launch a browser for unsuccessful HTTP responses.
            // In particular, 401, 403 and 429 indicate authentication,
            // access restrictions or rate limiting, not missing JavaScript.
            bool httpResponseSuccessful =
                page.StatusCode >= 200 &&
                page.StatusCode < 300;

            bool extractionIncomplete =
                !result.IsSuccessful;

            if (httpResponseSuccessful && extractionIncomplete)
            {
                cancellationToken.ThrowIfCancellationRequested();

                _logger.LogInformation(
                    "Static HTML extraction was incomplete for {Url}. " +
                    "Attempting browser-rendered extraction.",
                    productUrl);

                try
                {
                    // -------------------------------------------------
                    // STEP 4: Retrieve browser-rendered HTML.
                    // -------------------------------------------------

                    // Playwright allows JavaScript-rendered product content
                    // to load when it is not present in the original HTML.
                    var browserPage = await _playwrightProvider.GetPageAsync(
                        productUrl,
                        cancellationToken);

                    cancellationToken.ThrowIfCancellationRequested();

                    // -------------------------------------------------
                    // STEP 5: Reuse the same HTML extraction pipeline.
                    // -------------------------------------------------

                    // Do not introduce a second set of parsing rules for
                    // browser content. The same parser handles both sources.
                    var browserResult = ExtractFromHtml(browserPage.Html);

                    // Use browser results only when they contain a valid
                    // product name and a positive selling price.
                    if (browserResult.IsSuccessful)
                    {
                        result = browserResult;

                        // Preserve the browser response metadata for the
                        // successful fallback attempt.
                        responseStatusCode = browserPage.StatusCode;
                        finalUrl = browserPage.FinalUrl;
                        pageRetrieved = true;

                        _logger.LogInformation(
                            "Playwright fallback successfully extracted " +
                            "product information from {Url}.",
                            productUrl);
                    }
                    else
                    {
                        // Keep the original static extraction result.
                        // A browser attempt that finds no valid product data
                        // should not overwrite potentially useful static data.
                        _logger.LogWarning(
                            "Playwright fallback did not find a valid " +
                            "product name and selling price for {Url}.",
                            productUrl);
                    }
                }
                catch (OperationCanceledException)
                    when (cancellationToken.IsCancellationRequested)
                {
                    // Cancellation is a caller decision, not an extraction
                    // failure. Allow the cancellation to propagate.
                    throw;
                }
                catch (Exception browserException)
                {
                    // Browser failure should not discard the original HTTP
                    // extraction result. Preserve it for diagnostics.
                    _logger.LogWarning(
                        browserException,
                        "Playwright fallback failed for {Url}. " +
                        "Keeping the static HTML extraction result.",
                        productUrl);
                }
            }

            // ---------------------------------------------------------
            // STEP 6: Finalize the extraction result.
            // ---------------------------------------------------------

            // Recalculate success using the final selected extraction result.
            result.IsSuccessful =
                !string.IsNullOrWhiteSpace(result.ProductName) &&
                result.SellingPrice.HasValue &&
                result.SellingPrice.Value > 0;

            // Provide a consistent failure reason when neither extraction
            // attempt produced the minimum required product information.
            result.FailureReason = result.IsSuccessful
                ? null
                : "Product name or valid selling price was not found.";

            // Include the time spent on both HTTP and browser collection.
            stopwatch.Stop();

            // Preserve the response information associated with the
            // selected extraction attempt.
            result.HttpStatusCode = responseStatusCode;
            result.FinalUrl = finalUrl;
            result.ResponseTimeMs = stopwatch.ElapsedMilliseconds;

            // Accessibility and extraction success are separate concepts.
            // A website can be accessible even if its product data is missing.
            result.AccessibilityStatus = pageRetrieved
                ? "Accessible"
                : "Unknown";

            result.ExtractedAt = DateTime.UtcNow;

            _logger.LogInformation(
                "Product extraction completed for {Url}. " +
                "Success: {Success}, Method: {Method}, Duration: {Duration}ms",
                productUrl,
                result.IsSuccessful,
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
            // This catch handles failures from the initial HTTP collection
            // or other unexpected errors outside the browser fallback block.
            _logger.LogError(
                ex,
                "Product extraction failed for {Url}.",
                productUrl);

            stopwatch.Stop();

            var httpException = ex as HttpRequestException;

            return new ProductExtractionResult
            {
                IsSuccessful = false,
                ExtractionMethod = "HTML",
                FailureReason = ex.Message,

                // Preserve an HTTP status even when the HTTP provider
                // throws an exception instead of returning a page.
                HttpStatusCode = responseStatusCode
                    ?? (httpException?.StatusCode.HasValue == true
                        ? (int)httpException.StatusCode.Value
                        : null),

                FinalUrl = finalUrl,
                ResponseTimeMs = stopwatch.ElapsedMilliseconds,

                // Classify accessibility independently from extraction success.
                AccessibilityStatus = GetAccessibilityStatus(
                    httpException?.StatusCode,
                    ex),

                ExtractedAt = DateTime.UtcNow
            };
        }
    }



    /// <summary>
    /// Classifies a failed HTTP collection attempt.
    /// This describes website accessibility, not product extraction success.
    /// </summary>
    private static string GetAccessibilityStatus(
        HttpStatusCode? statusCode,
        Exception exception)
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

        return statusCode.Value switch
        {
            HttpStatusCode.Unauthorized => "AccessDenied",
            HttpStatusCode.Forbidden => "AccessDenied",
            HttpStatusCode.NotFound => "NotFound",
            HttpStatusCode.RequestTimeout => "Timeout",
            HttpStatusCode.TooManyRequests => "RateLimited",

            _ when (int)statusCode.Value >= 500 => "ServerError",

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
