using SocialWebIntelligence.Core.Entities;

namespace SocialWebIntelligence.Core.DTOs
{
    /// <summary>
    /// Represents video information extracted from a public YouTube channel.
    /// This DTO transfers collected video data from the extraction layer
    /// to the persistence and application layers.
    /// </summary>
    public class YouTubeVideoDTO
    {
        /// <summary>
        /// YouTube's unique identifier for the video.
        /// Used to identify existing videos and prevent duplicate records.
        /// </summary>
        public string VideoId { get; set; } = string.Empty;

        /// <summary>
        /// Title displayed on the YouTube video.
        /// </summary>
        public string Title { get; set; } = string.Empty;

        /// <summary>
        /// Video description, when publicly available.
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// Direct URL of the YouTube video.
        /// </summary>
        public string VideoUrl { get; set; } = string.Empty;

        /// <summary>
        /// URL of the video's thumbnail image, when available.
        /// </summary>
        public string? ThumbnailUrl { get; set; }

        /// <summary>
        /// Date and time when the video was published.
        /// May be null if YouTube does not expose a reliable date.
        /// </summary>
        public DateTime? PublishedAt { get; set; }

        /// <summary>
        /// Video duration.
        /// May be null when duration information is unavailable.
        /// </summary>
        public TimeSpan? Duration { get; set; }

        /// <summary>
        /// Indicates whether the video is classified as a YouTube Short.
        /// </summary>
        public bool IsShort { get; set; }

        /// <summary>
        /// Total number of views recorded for the video at collection time.
        /// Nullable because view counts may not always be available.
        /// </summary>
        public long? TotalViews { get; set; }

        /// <summary>
        /// Foreign key linking this video to its registered YouTube channel profile.
        /// </summary>
        public int YouTubeChannelProfileId { get; set; }

        /// <summary>
        /// Navigation property for accessing the channel that owns this video.
        /// </summary>
        public YouTubeChannelProfile YouTubeChannelProfile { get; set; } = null!;
    }
}