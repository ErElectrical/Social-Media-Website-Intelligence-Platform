namespace SocialWebIntelligence.Web.ViewModels.CompetitorPrice;

/// <summary>
/// Holds the products registered under one competitor website.
/// </summary>
public class CompetitorProductListViewModel
{
    public int WebsiteId { get; set; }
    public string WebsiteName { get; set; } = string.Empty;
    public string CompetitorName { get; set; } = string.Empty;

    public int CompetitorId { get; set; }

    public List<CompetitorProductItemViewModel> Products { get; set; }
        = new();
}

/// <summary>
/// Displays product details and its most recent recorded price.
/// </summary>
public class CompetitorProductItemViewModel
{
    public int Id { get; set; }

    
    public string ProductName { get; set; } = string.Empty;
    public string? SKU { get; set; }
    public string? Brand { get; set; }
    public string? Model { get; set; }
    public string ProductUrl { get; set; } = string.Empty;

    public decimal? LatestSellingPrice { get; set; }

    
    public decimal? PreviousSellingPrice { get; set; }


    public decimal? PriceChangeAmount { get; set; }

    
    public decimal? PriceChangePercentage { get; set; }


    public string? PriceChangeType { get; set; }
    public string? Currency { get; set; }
    public string? Availability { get; set; }
    public DateTime? LastCollectedAt { get; set; }
}