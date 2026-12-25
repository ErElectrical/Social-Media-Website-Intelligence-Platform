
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
    //private readonly HttpClientWebsiteContentProvider _httpProviderhybrid;
    private readonly ILogger<HtmlProductExtractor> _logger;

    // Use the acquisition abstraction so product collection can use
    // either static HTTP HTML or the permitted Playwright fallback.
    private readonly IWebsiteContentProvider _httpProvider;

    /// <summary>
    /// Initializes the extractor with the existing HTTP content provider
    /// and a logger for recording extraction activity.
    /// </summary>
    public HtmlProductExtractor(
         IWebsiteContentProvider httpProvider,
        //HttpClientWebsiteContentProvider httpProviderhybrid,
        ILogger<HtmlProductExtractor> logger)
    {
        _httpProvider = httpProvider;
        _logger = logger;
        //_httpProviderhybrid = httpProviderhybrid;
    }

    /// <summary>
    /// Downloads a product page and extracts basic product information
    /// from commonly used HTML metadata.
    /// </summary>
    public async Task<ProductExtractionResult> ExtractAsync(
        string productUrl,
        CancellationToken cancellationToken = default)
    {

        // Track the complete collection and extraction duration.
        var stopwatch = Stopwatch.StartNew();

        // Preserve response details so they are available even if parsing fails.
        int? responseStatusCode = null;
        string? finalUrl = null;
        bool pageRetrieved = false;
        try
        {

            

            // Download the original HTML without launching a browser.
            var page = await _httpProvider.GetPageAsync(
                productUrl,
                cancellationToken);

            // Preserve HTTP metadata before starting product extraction.
            responseStatusCode = page.StatusCode;
            finalUrl = page.FinalUrl;
            pageRetrieved = true;

            // Load the HTML into HtmlAgilityPack for parsing.
            var document = new HtmlDocument();
            document.LoadHtml(page.Html);

            // Extract information from common product metadata fields.
            //var result = new ProductExtractionResult
            //{
            //    ProductName = GetMetadataValue(
            //        document,
            //        "og:title",
            //        "product:name",
            //        "title"),

            //    Brand = GetMetadataValue(
            //        document,
            //        "product:brand",
            //        "brand"),

            //    SKU = GetMetadataValue(
            //        document,
            //        "product:retailer_item_id",
            //        "sku"),

            //    SellingPrice = GetPrice(
            //        document,
            //        "product:price:amount",
            //        "og:price:amount",
            //        "price"),

            //    Currency = GetMetadataValue(
            //        document,
            //        "product:price:currency",
            //        "og:price:currency"),

            //    Availability = GetAvailability(document),

            //    ExtractionMethod = "HTML"
            //};

            // First attempt: extract structured product information from JSON-LD.
            // JSON-LD is generally more reliable than ordinary HTML metadata.
            var result = ExtractFromJsonLd(document);

            // Second attempt: use HTML metadata for any fields JSON-LD did not provide.
            // This allows both extraction methods to complement each other.
            result.ProductName ??= GetMetadataValue(
                document, "og:title", "product:name", "title");

            result.Brand ??= GetMetadataValue(
                document, "product:brand", "brand");

            result.SKU ??= GetMetadataValue(
                document, "product:retailer_item_id", "sku");

            result.SellingPrice ??= GetPrice(
                document, "product:price:amount", "og:price:amount", "price");

            // Third attempt: read the visible product price from the HTML.
            // Some websites provide a malformed JSON-LD block and do not
            // expose the selling price through metadata tags.
            if (!result.SellingPrice.HasValue)
            {
                var visiblePriceText = GetVisiblePriceText(document);

                var visiblePrice = ParsePriceText(visiblePriceText);

                if (visiblePrice.HasValue)
                {
                    result.SellingPrice = visiblePrice;

                    // The visible price was obtained directly from HTML.
                    result.ExtractionMethod = "HTML";
                }

                // The rupee symbol identifies the displayed currency as INR.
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
            if (string.IsNullOrWhiteSpace(result.ProductName))
            {
                result.ProductName = document.DocumentNode
                    .SelectSingleNode("//title")
                    ?.InnerText.Trim();
            }

            // A valid extraction requires a product name and a positive selling price.
            result.IsSuccessful =
                !string.IsNullOrWhiteSpace(result.ProductName) &&
                result.SellingPrice.HasValue &&
                result.SellingPrice.Value > 0;

            if (!result.IsSuccessful)
            {
                result.FailureReason =
                    "Product name or valid selling price was not found.";
            }
            else
            {
                result.FailureReason = null;
            }

            // Stop the timer after the complete download and extraction operation.
            stopwatch.Stop();

            // Preserve HTTP response metadata for successful as well as
            // unsuccessful product extraction attempts.
            result.HttpStatusCode = responseStatusCode;
            result.FinalUrl = finalUrl;
            result.ResponseTimeMs = stopwatch.ElapsedMilliseconds;

            // Accessibility and extraction success are separate concepts.
            // A page can be accessible even when its product price is missing.
            result.AccessibilityStatus = "Accessible";

            // Record the actual extraction completion time in UTC.
            result.ExtractedAt = DateTime.UtcNow;

            _logger.LogInformation(
                "HTML extraction completed for {Url}. Success: {Success}",
                productUrl,
                result.IsSuccessful);

            return result;
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            // Do not convert a requested cancellation into an extraction failure.
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "HTML product extraction failed for {Url}.",
                productUrl);

            stopwatch.Stop();

            var httpException = ex as HttpRequestException;

            return new ProductExtractionResult
            {
                IsSuccessful = false,
                ExtractionMethod = "HTML",
                FailureReason = ex.Message,

                // Preserve the HTTP response when one was received.
                HttpStatusCode = responseStatusCode
                    ?? (httpException?.StatusCode.HasValue == true
                        ? (int)httpException.StatusCode.Value
                        : null),

                FinalUrl = finalUrl,
                ResponseTimeMs = stopwatch.ElapsedMilliseconds,

                // A page that was successfully retrieved is accessible,
                // even if product parsing subsequently fails.
                AccessibilityStatus = pageRetrieved
                    ? "Accessible"
                    : GetAccessibilityStatus(
                        httpException?.StatusCode,
                        ex)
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

        if (priceNode == null)
            return null;

        return HtmlEntity.DeEntitize(priceNode.InnerText).Trim();
    }

    /// <summary>
    /// Converts a displayed price such as ₹30,999 into a decimal value.
    /// Currency symbols and thousands separators are removed before parsing.
    /// </summary>
    private static decimal? ParsePriceText(string? priceText)
    {
        if (string.IsNullOrWhiteSpace(priceText))
            return null;

        var normalizedPrice = priceText
            .Replace(",", string.Empty)
            .Replace("₹", string.Empty)
            .Replace("$", string.Empty)
            .Replace("€", string.Empty)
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
        var availability = GetMetadataValue(
            document,
            "product:availability",
            "availability");

        if (string.IsNullOrWhiteSpace(availability))
            return "Unknown";

        var value = availability.ToLowerInvariant();

        if (value.Contains("instock"))
            return "InStock";

        if (value.Contains("outofstock") ||
            value.Contains("out of stock"))
            return "OutOfStock";

        if (value.Contains("preorder") ||
            value.Contains("pre-order"))
            return "PreOrder";

        return "Unknown";
    }
}
