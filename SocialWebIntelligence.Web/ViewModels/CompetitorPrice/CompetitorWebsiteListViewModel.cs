
namespace SocialWebIntelligence.Web.ViewModels.CompetitorPrice;

/// <summary>
/// Displays a competitor and its registered websites.
/// </summary>
public class CompetitorWebsiteListViewModel
{
    public int CompetitorId { get; set; }

    public string CompetitorName { get; set; } = string.Empty;

    public List<CompetitorWebsiteItemViewModel> Websites { get; set; }
        = new();
}

/// <summary>
/// Represents one website in the competitor website list.
/// </summary>
public class CompetitorWebsiteItemViewModel
{
    public int Id { get; set; }

    public string WebsiteName { get; set; } = string.Empty;

    public string Url { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? LastCollectedAt { get; set; }
}
