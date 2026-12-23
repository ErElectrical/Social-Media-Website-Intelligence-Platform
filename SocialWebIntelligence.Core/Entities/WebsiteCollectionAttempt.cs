
namespace SocialWebIntelligence.Core.Entities;

/// <summary>
/// Records an individual attempt to collect content from a competitor website.
/// Multiple attempts are retained to maintain website accessibility history.
/// </summary>
public class WebsiteCollectionAttempt
{
    /// <summary>
    /// Unique identifier of this collection attempt.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Foreign key referencing the monitored competitor website.
    /// </summary>
    public int CompetitorWebsiteId { get; set; }

    /// <summary>
    /// Collection mechanism used: HttpClient or Playwright.
    /// </summary>
    public string CollectionMethod { get; set; } = string.Empty;

    /// <summary>
    /// HTTP response status code.
    /// Null when no HTTP response was received.
    /// </summary>
    public int? StatusCode { get; set; }

    /// <summary>
    /// Final URL after redirects, if available.
    /// </summary>
    public string? FinalUrl { get; set; }

    /// <summary>
    /// Classification of the collection result.
    /// Examples: Accessible, AccessDenied, NotFound,
    /// RateLimited, ServerError, Timeout, ConnectionFailed.
    /// </summary>
    public string AccessibilityStatus { get; set; } = string.Empty;

    /// <summary>
    /// Describes why the collection attempt failed, if applicable.
    /// </summary>
    public string? FailureReason { get; set; }

    /// <summary>
    /// Total time taken by the collection attempt, in milliseconds.
    /// </summary>
    public long ResponseTimeMs { get; set; }

    /// <summary>
    /// UTC date and time when the attempt occurred.
    /// </summary>
    public DateTime CollectedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Navigation property to the monitored competitor website.
    /// </summary>
    public CompetitorWebsite? CompetitorWebsite { get; set; }
}
