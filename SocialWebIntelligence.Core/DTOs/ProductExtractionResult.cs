
namespace SocialWebIntelligence.Core.DTOs;

/// <summary>
/// Represents the result of extracting product information
/// from a competitor's product page.
///
/// This DTO transfers extracted data between the extraction,
/// validation and database persistence components.
/// It is not a database entity.
/// </summary>
public class ProductExtractionResult
{
    /// <summary>
    /// Indicates whether sufficient valid product information
    /// was extracted successfully.
    /// </summary>
    public bool IsSuccessful { get; set; }

    /// <summary>
    /// Name of the extracted product.
    /// </summary>
    public string? ProductName { get; set; }

    /// <summary>
    /// Brand of the product, when available.
    /// </summary>
    public string? Brand { get; set; }

    /// <summary>
    /// Product SKU, when available.
    /// </summary>
    public string? SKU { get; set; }

    /// <summary>
    /// Product model number, when available.
    /// </summary>
    public string? Model { get; set; }

    /// <summary>
    /// Original or regular price displayed on the website.
    /// </summary>
    public decimal? RegularPrice { get; set; }

    /// <summary>
    /// Current selling price displayed on the website.
    /// </summary>
    public decimal? SellingPrice { get; set; }

    /// <summary>
    /// ISO currency code, such as INR, USD or EUR.
    /// </summary>
    public string? Currency { get; set; }

    /// <summary>
    /// Availability reported by the competitor website.
    /// Examples: InStock, OutOfStock, PreOrder, Unknown.
    /// </summary>
    public string Availability { get; set; } = "Unknown";

    /// <summary>
    /// Extraction technique that produced the result.
    /// Examples: JSON-LD, HTML, Playwright.
    /// </summary>
    public string? ExtractionMethod { get; set; }



    /// <summary>
    /// Describes the page acquisition path used during collection.
    ///
    /// Examples:
    /// HttpClient
    /// HttpClient+CDP
    ///
    /// This is separate from ExtractionMethod, which describes
    /// how product information was parsed from the retrieved HTML.
    /// </summary>
    public string? CollectionMethod { get; set; }

    /// <summary>
    /// Preserves the initial HTTP status when a browser fallback is attempted.
    ///
    /// This helps diagnose cases where HttpClient receives 403 but CDP
    /// subsequently receives a different response.
    /// </summary>
    public int? InitialHttpStatusCode { get; set; }


    /// <summary>
    /// Explains why extraction failed or data was rejected.
    /// Useful for debugging collection failures.
    /// </summary>
    public string? FailureReason { get; set; }

    /// <summary>
    /// Date and time when extraction completed.
    /// Stored in UTC.
    /// </summary>
    public DateTime ExtractedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// HTTP response status received during collection.
    /// Null when the request did not receive an HTTP response.
    /// </summary>
    public int? HttpStatusCode { get; set; }

    /// <summary>
    /// Final page URL after redirects, when available.
    /// </summary>
    public string? FinalUrl { get; set; }

    /// <summary>
    /// Total duration of the collection and extraction attempt.
    /// </summary>
    public long ResponseTimeMs { get; set; }

    /// <summary>
    /// Describes website accessibility independently of extraction success.
    /// Examples: Accessible, AccessDenied, NotFound, RateLimited,
    /// ServerError, Timeout, ConnectionFailed.
    /// </summary>
    public string AccessibilityStatus { get; set; } = "Unknown";
}
