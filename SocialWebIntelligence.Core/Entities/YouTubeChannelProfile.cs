namespace SocialWebIntelligence.Core.Entities;

/// <summary>
/// Stores the latest extracted public profile information
/// for a registered YouTube channel.
///
/// DESIGN:
/// This is separate from SocialMediaAccount because the shared
/// account entity must support multiple social media platforms.
///
/// RELATIONSHIP:
/// One registered social media account can have one latest
/// YouTube channel profile.
/// </summary>
public class YouTubeChannelProfile
{
    public int Id { get; set; }

    /// <summary>
    /// Parent registered social media account.
    /// This also provides the tenant ownership relationship.
    /// </summary>
    public int SocialMediaAccountId { get; set; }

    /// <summary>
    /// YouTube's permanent channel identifier.
    /// Example: UCOhHO2ICt0ti9KAh-QHvttQ
    /// </summary>
    public string ChannelId { get; set; } = string.Empty;

    /// <summary>
    /// Publicly displayed channel name.
    /// </summary>
    public string ChannelName { get; set; } = string.Empty;

    /// <summary>
    /// Channel handle, for example @TechnicalGuruji.
    /// </summary>
    public string? Handle { get; set; }

    /// <summary>
    /// Canonical channel URL.
    /// </summary>
    public string ChannelUrl { get; set; } = string.Empty;

    /// <summary>
    /// Public channel description.
    /// May contain long-form text.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Public profile image URL.
    /// </summary>
    public string? ProfileImageUrl { get; set; }

    /// <summary>
    /// Public channel banner image URL, when available.
    /// </summary>
    public string? BannerImageUrl { get; set; }

    /// <summary>
    /// Parsed subscriber count.
    /// This may be approximate because YouTube abbreviates
    /// publicly displayed counts.
    /// </summary>
    public long? SubscriberCount { get; set; }

    /// <summary>
    /// Original subscriber count text, for example 23.7M.
    /// Preserves the value displayed by YouTube.
    /// </summary>
    public string? SubscriberCountDisplay { get; set; }

    /// <summary>
    /// Parsed video count. May be approximate.
    /// </summary>
    public long? VideoCount { get; set; }

    /// <summary>
    /// Original video count text, for example 6.4K.
    /// </summary>
    public string? VideoCountDisplay { get; set; }

    /// <summary>
    /// Total channel views, if a reliable public value is available.
    /// Null when the source does not provide it.
    /// </summary>
    public long? TotalViews { get; set; }

    /// <summary>
    /// Time when this profile was last successfully collected.
    /// Stored in UTC.
    /// </summary>
    public DateTime LastCollectedAt { get; set; }

    /// <summary>
    /// Navigation property to the registered social media account.
    /// </summary>
    public SocialMediaAccount SocialMediaAccount { get; set; } = null!;
}