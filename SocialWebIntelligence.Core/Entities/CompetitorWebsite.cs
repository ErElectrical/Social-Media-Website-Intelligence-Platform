
namespace SocialWebIntelligence.Core.Entities;

/// <summary>
/// Represents a website belonging to a competitor.
/// A competitor can have multiple websites.
/// </summary>
public class CompetitorWebsite
{
    /// <summary>
    /// Unique identifier of the competitor website.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Foreign key referencing the competitor company.
    /// Tenant ownership is inherited through this relationship.
    /// </summary>
    public int CompetitorId { get; set; }

    /// <summary>
    /// Website name or label, such as Main Store or Official Website.
    /// </summary>
    public string WebsiteName { get; set; } = string.Empty;

    /// <summary>
    /// Base URL of the competitor website.
    /// </summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>
    /// Determines whether this website should be monitored.
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Date and time when the website was registered.
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Date and time of the last successful collection.
    /// </summary>
    public DateTime? LastCollectedAt { get; set; }

    /// <summary>
    /// Navigation property to the owning competitor.
    /// </summary>
    public Competitor? Competitor { get; set; }

    /// <summary>
    /// Historical collection attempts for this website.
    /// </summary>
    public ICollection<WebsiteCollectionAttempt> CollectionAttempts
    { get; set; } = new List<WebsiteCollectionAttempt>();
}
