
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace SocialWebIntelligence.Web.ViewModels.CompetitorPrice;

/// <summary>
/// Holds the product URL submitted for extraction
/// and the product information returned for user review.
/// </summary>
public class CompetitorProductExtractionViewModel
{
    /// <summary>
    /// Selected registered competitor website.
    /// </summary>
    [Required]
    public int CompetitorWebsiteId { get; set; }

    /// <summary>
    /// URL of the specific product page.
    /// </summary>
    [Required]
    [Url]
    [StringLength(2048)]
    public string ProductUrl { get; set; } = string.Empty;

    /// <summary>
    /// Available competitor websites for the selection dropdown.
    /// </summary>
    public List<SelectListItem> CompetitorWebsites { get; set; }
        = new();

    // Extracted product information.
    // These fields will be populated after extraction.

    public string? ProductName { get; set; }

    public string? SKU { get; set; }

    public string? Brand { get; set; }

    public string? Model { get; set; }

    public decimal? RegularPrice { get; set; }

    public decimal? SellingPrice { get; set; }

    public string? Currency { get; set; }

    public string Availability { get; set; } = "Unknown";

    public string? ExtractionMethod { get; set; }

    /// <summary>
    /// Indicates whether extraction returned usable product information.
    /// </summary>
    public bool ExtractionCompleted { get; set; }

    /// <summary>
    /// Explains why extraction failed, or why the result could not be saved.
    /// </summary>
    public string? FailureReason { get; set; }

    /// <summary>
    /// ID of the product saved after successful extraction.
    /// </summary>
    public int? SavedProductId { get; set; }
}
