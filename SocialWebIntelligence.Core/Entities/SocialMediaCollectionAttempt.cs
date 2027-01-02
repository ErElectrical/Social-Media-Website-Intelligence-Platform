namespace SocialWebIntelligence.Core.Entities;

/// <summary>
/// Records one collection execution for a registered social media account.
///
/// A collection attempt represents the complete collection operation,
/// regardless of the social media platform (YouTube, Instagram, Facebook, etc.).
///
/// Multiple attempts can exist for the same SocialMediaAccount, allowing
/// collection history to be reviewed over time.
/// </summary>
public class SocialMediaCollectionAttempt
{
    /// <summary>
    /// Unique identifier for this collection attempt.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Identifies the registered social media account being collected.
    /// This relationship also provides the ownership path for tenant isolation.
    /// </summary>
    public int SocialMediaAccountId { get; set; }

    /// <summary>
    /// UTC timestamp when the collection operation started.
    /// </summary>
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// UTC timestamp when the collection operation finished.
    /// Null indicates that the attempt has not yet reached a terminal state.
    /// </summary>
    public DateTime? CompletedAt { get; set; }

    /// <summary>
    /// Current outcome of the collection operation.
    /// Expected values: Running, Succeeded, Partial, Failed.
    /// </summary>
    public string Status { get; set; } = "Running";

    /// <summary>
    /// Total number of valid records discovered during collection.
    /// For YouTube, this includes regular videos and Shorts.
    /// </summary>
    public int RecordsDiscovered { get; set; }

    /// <summary>
    /// Number of newly inserted records.
    /// </summary>
    public int RecordsInserted { get; set; }

    /// <summary>
    /// Number of existing records updated.
    /// </summary>
    public int RecordsUpdated { get; set; }

    /// <summary>
    /// Describes the failure or partial-collection reason, if applicable.
    /// Null when no error occurred.
    /// </summary>
    public string? FailureReason { get; set; }

    /// <summary>
    /// Navigation property for the registered social media account.
    /// </summary>
    public SocialMediaAccount SocialMediaAccount { get; set; } = null!;
}