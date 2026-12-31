namespace SocialWebIntelligence.Core.DTOs;

/// <summary>
/// Contains structured public information extracted from
/// a rendered YouTube channel page.
///
/// PURPOSE:
/// Separates HTML extraction results from database entities.
/// The extraction service produces this DTO, and the persistence
/// service maps it into YouTubeChannelProfile.
/// </summary>
public class YouTubeChannelProfileDto
{
    public string ChannelId { get; set; } = string.Empty;

    public string ChannelName { get; set; } = string.Empty;

    public string? Handle { get; set; }

    public string ChannelUrl { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string? ProfileImageUrl { get; set; }

    public string? BannerImageUrl { get; set; }

    /// <summary>
    /// Numeric subscriber count parsed from the public display.
    /// May be approximate.
    /// </summary>
    public long? SubscriberCount { get; set; }

    public string? SubscriberCountDisplay { get; set; }

    /// <summary>
    /// Numeric video count parsed from the public display.
    /// May be approximate.
    /// </summary>
    public long? VideoCount { get; set; }

    public string? VideoCountDisplay { get; set; }

    public long? TotalViews { get; set; }
}