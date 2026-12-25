
namespace SocialWebIntelligence.Web.ViewModels.CompetitorPrice;

/// <summary>
/// Contains the summary metrics and detailed data required
/// by the Competitor Price Intelligence dashboard.
/// All values must be calculated from the current user's
/// accessible tenant data.
/// </summary>
public class CompetitorPriceDashboardViewModel
{
    // Overall monitoring statistics.
    public int TotalCompetitors { get; set; }
    public int ActiveCompetitors { get; set; }

    public int TotalWebsites { get; set; }
    public int ActiveWebsites { get; set; }

    public int TotalProducts { get; set; }

    // Price movement statistics for the selected dashboard period.
    public int TotalPriceChanges { get; set; }
    public int PriceIncreases { get; set; }
    public int PriceDecreases { get; set; }

    // Collection health statistics.
    public int TotalCollectionAttempts { get; set; }
    public int SuccessfulCollectionAttempts { get; set; }
    public int FailedCollectionAttempts { get; set; }

    /// <summary>
    /// Percentage of successful collection attempts.
    /// Null when there are no collection attempts.
    /// </summary>
    public decimal? CollectionSuccessRate { get; set; }

    // Dashboard detail sections.
    public List<RecentPriceChangeViewModel> RecentPriceChanges { get; set; }
        = new();

    public List<DailyPriceMovementViewModel> DailyPriceMovements { get; set; }
        = new();

    public List<CompetitorDashboardSummaryViewModel> CompetitorSummaries { get; set; }
        = new();

    public List<RecentCollectionFailureViewModel> RecentCollectionFailures { get; set; }
        = new();
}

/// <summary>
/// Represents a recent increase, decrease, or currency change
/// recorded for a competitor product.
/// </summary>
public class RecentPriceChangeViewModel
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string CompetitorName { get; set; } = string.Empty;

    public decimal? PreviousSellingPrice { get; set; }
    public decimal? SellingPrice { get; set; }

    public decimal? PriceChangeAmount { get; set; }
    public decimal? PriceChangePercentage { get; set; }

    public string Currency { get; set; } = string.Empty;
    public string PriceChangeType { get; set; } = string.Empty;

    public DateTime CollectedAt { get; set; }
}

/// <summary>
/// Holds daily price movement counts for the dashboard chart.
/// </summary>
public class DailyPriceMovementViewModel
{
    public DateTime Date { get; set; }

    public int Increases { get; set; }
    public int Decreases { get; set; }
    public int Unchanged { get; set; }
}

/// <summary>
/// Provides a competitor-level overview for comparison.
/// </summary>
public class CompetitorDashboardSummaryViewModel
{
    public int CompetitorId { get; set; }
    public string CompetitorName { get; set; } = string.Empty;

    public int WebsiteCount { get; set; }
    public int ProductCount { get; set; }

    public int PriceIncreases { get; set; }
    public int PriceDecreases { get; set; }
}

/// <summary>
/// Represents a recent failed website collection attempt.
/// </summary>
public class RecentCollectionFailureViewModel
{
    public string CompetitorName { get; set; } = string.Empty;
    public string WebsiteName { get; set; } = string.Empty;
    public string AccessibilityStatus { get; set; } = string.Empty;

    public int? StatusCode { get; set; }
    public string? FailureReason { get; set; }

    public DateTime CollectedAt { get; set; }
}
