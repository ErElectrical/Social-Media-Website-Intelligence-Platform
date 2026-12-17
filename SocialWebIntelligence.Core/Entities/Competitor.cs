
namespace SocialWebIntelligence.Core.Entities;

/// <summary>
/// Represents a competitor company monitored by a client
/// through the Competitor Price Intelligence module.
/// </summary>
public class Competitor
{
    /// <summary>
    /// Unique identifier of the competitor.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Identifies the client who owns this competitor record.
    /// Prevents competitor data from being shared across tenants.
    /// </summary>
    public int ClientId { get; set; }

    /// <summary>
    /// Name of the competitor company.
    /// </summary>
    public string CompanyName { get; set; } = string.Empty;

    /// <summary>
    /// Optional description or notes about the competitor.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Determines whether this competitor is actively monitored.
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Date and time when the competitor was registered.
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Websites associated with this competitor.
    /// </summary>
    public ICollection<CompetitorWebsite> Websites { get; set; }
        = new List<CompetitorWebsite>();
}
