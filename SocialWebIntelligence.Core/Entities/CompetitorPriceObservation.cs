
namespace SocialWebIntelligence.Core.Entities;

/// <summary>
/// Stores one successful price observation for a competitor product.
/// Each successful collection creates a new record.
/// Historical observations are never overwritten.
/// </summary>
public class CompetitorPriceObservation
{
    public int Id { get; set; }

    /// <summary>
    /// Product associated with this price observation.
    /// </summary>
    public int CompetitorProductId { get; set; }

    /// <summary>
    /// Original or regular price, when available.
    /// </summary>
    public decimal? RegularPrice { get; set; }

    /// <summary>
    /// Current selling price displayed on the website.
    /// </summary>
    public decimal? SellingPrice { get; set; }

    /// <summary>
    /// ISO currency code, such as INR, USD or EUR.
    /// </summary>
    public string Currency { get; set; } = string.Empty;

    /// <summary>
    /// Availability reported by the competitor website.
    /// </summary>
    public string Availability { get; set; } = "Unknown";

    /// <summary>
    /// Date and time when this information was collected.
    /// </summary>
    public DateTime CollectedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Extraction method used to obtain the information.
    /// Examples: JSON-LD, HTML, WebsiteAdapter.
    /// </summary>
    public string ExtractionMethod { get; set; } = string.Empty;

    /// <summary>
    /// Navigation property to the associated product.
    /// </summary>
    public CompetitorProduct? CompetitorProduct { get; set; }
}
