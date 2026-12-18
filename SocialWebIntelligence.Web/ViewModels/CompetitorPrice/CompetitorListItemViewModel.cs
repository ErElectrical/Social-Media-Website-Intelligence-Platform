
namespace SocialWebIntelligence.Web.ViewModels.CompetitorPrice;

/// <summary>
/// Contains competitor information displayed in the competitor list.
/// </summary>
public class CompetitorListItemViewModel
{
    public int Id { get; set; }

    public string CompanyName { get; set; } = string.Empty;

    public string? Description { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }

    // Number of websites registered for this competitor.
    public int WebsiteCount { get; set; }
}
