
namespace SocialWebIntelligence.Core.Entities;

/// <summary>
/// Represents a product discovered or registered
/// from a competitor's website.
/// Price history is stored separately.
/// </summary>
public class CompetitorProduct
{
    public int Id { get; set; }

    /// <summary>
    /// Website from which this product was discovered.
    /// Tenant ownership is inherited through this relationship.
    /// </summary>
    public int CompetitorWebsiteId { get; set; }

    /// <summary>
    /// Product name extracted from the product page.
    /// </summary>
    public string ProductName { get; set; } = string.Empty;

    /// <summary>
    /// Product SKU, if available.
    /// </summary>
    public string? SKU { get; set; }

    /// <summary>
    /// Product brand, if available.
    /// </summary>
    public string? Brand { get; set; }

    /// <summary>
    /// Product model number, if available.
    /// </summary>
    public string? Model { get; set; }

    /// <summary>
    /// Canonical URL of the product page.
    /// </summary>
    public string ProductUrl { get; set; } = string.Empty;

    /// <summary>
    /// Date and time when the product was registered.
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Date and time when product information was last updated.
    /// </summary>
    public DateTime? LastUpdatedAt { get; set; }

    /// <summary>
    /// Navigation property to the competitor website.
    /// </summary>
    public CompetitorWebsite? CompetitorWebsite { get; set; }

    /// <summary>
    /// Historical price observations for this product.
    /// </summary>
    public ICollection<CompetitorPriceObservation> PriceObservations
    { get; set; } = new List<CompetitorPriceObservation>();
}
