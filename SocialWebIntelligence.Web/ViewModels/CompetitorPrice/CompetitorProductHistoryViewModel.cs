
namespace SocialWebIntelligence.Web.ViewModels.CompetitorPrice;

/// <summary>
/// Holds product information and its complete price observation history.
/// Used by the individual competitor product history page.
/// </summary>
public class CompetitorProductHistoryViewModel
{
    public int ProductId { get; set; }

    public int WebsiteId { get; set; }

    public int CompetitorId { get; set; }

    public string ProductName { get; set; } = string.Empty;

    public string? SKU { get; set; }

    public string? Brand { get; set; }

    public string? Model { get; set; }

    public string ProductUrl { get; set; } = string.Empty;

    public string WebsiteName { get; set; } = string.Empty;

    public string CompetitorName { get; set; } = string.Empty;

    /// <summary>
    /// Most recent selling price observation.
    /// </summary>
    public decimal? LatestSellingPrice { get; set; }

    public string? Currency { get; set; }

    /// <summary>
    /// All recorded observations, newest first.
    /// </summary>
    public List<CompetitorPriceHistoryItemViewModel> History { get; set; } = new();
}

/// <summary>
/// Represents one historical price observation for a product.
/// </summary>
public class CompetitorPriceHistoryItemViewModel
{
    public int Id { get; set; }

    public decimal? RegularPrice { get; set; }

    public decimal? SellingPrice { get; set; }

    public decimal? PreviousSellingPrice { get; set; }

    public decimal? PriceChangeAmount { get; set; }

    public decimal? PriceChangePercentage { get; set; }

    public string? PriceChangeType { get; set; }

    public string? Currency { get; set; }

    public string? Availability { get; set; }

    public string? ExtractionMethod { get; set; }

    public DateTime CollectedAt { get; set; }
}
