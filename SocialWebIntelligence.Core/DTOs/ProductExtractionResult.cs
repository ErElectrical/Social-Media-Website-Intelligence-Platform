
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
    /// Explains why extraction failed or data was rejected.
    /// Useful for debugging collection failures.
    /// </summary>
    public string? FailureReason { get; set; }

    /// <summary>
    /// Date and time when extraction completed.
    /// Stored in UTC.
    /// </summary>
    public DateTime ExtractedAt { get; set; } = DateTime.UtcNow;
}
