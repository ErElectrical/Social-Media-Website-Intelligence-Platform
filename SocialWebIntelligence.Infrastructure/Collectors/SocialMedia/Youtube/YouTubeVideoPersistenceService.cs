
using Microsoft.EntityFrameworkCore;
using SocialWebIntelligence.Core.DTOs;
using SocialWebIntelligence.Core.Entities;
using SocialWebIntelligence.Infrastructure.Data;

namespace SocialWebIntelligence.Infrastructure.Services.SocialMedia.YouTube;

/// <summary>
/// Persists videos discovered from a YouTube channel.
///
/// RESPONSIBILITIES:
/// - Associate videos with their YouTube channel profile.
/// - Insert newly discovered videos.
/// - Update metadata for videos already collected.
/// - Prevent duplicate video records.
///
/// Existing videos are not deleted when a new collection runs.
/// This preserves previously collected video history.
/// </summary>
public sealed class YouTubeVideoPersistenceService
{
    private readonly SocialWebIntelligenceDbContext _dbContext;

    /// <summary>
    /// Receives the application database context.
    /// </summary>
    public YouTubeVideoPersistenceService(
        SocialWebIntelligenceDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <summary>
    /// Saves discovered videos for an existing YouTube channel profile.
    /// Returns the number of inserted or updated records.
    /// </summary>
    public async Task<(int Inserted, int Updated)> SaveAsync(
        YouTubeChannelProfile channelProfile,
        IReadOnlyCollection<YouTubeVideoDTO> videoDtos,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(channelProfile);
        ArgumentNullException.ThrowIfNull(videoDtos);

        if (channelProfile.Id <= 0)
        {
            throw new ArgumentException(
                "A persisted YouTube channel profile is required.",
                nameof(channelProfile));
        }

        // Ignore invalid records and collapse duplicate IDs before
        // querying the database.
        var validVideos = videoDtos
            .Where(x =>
                x != null &&
                !string.IsNullOrWhiteSpace(x.VideoId) &&
                !string.IsNullOrWhiteSpace(x.Title) &&
                !string.IsNullOrWhiteSpace(x.VideoUrl))
            .GroupBy(x => x.VideoId.Trim())
            .Select(group => group.First())
            .ToList();

        if (validVideos.Count == 0)
            return (0,0);

        var videoIds = validVideos
            .Select(x => x.VideoId.Trim())
            .ToList();

        // Find existing records so we can update them instead of
        // attempting to insert duplicate primary keys.
        var existingVideos = await _dbContext.YouTubeVideos
            .Where(x => videoIds.Contains(x.VideoId))
            .ToDictionaryAsync(
                x => x.VideoId,
                cancellationToken);

        int insertedRecords = 0;
        int updatedRecords = 0;
        int affectedRecords = 0;

        foreach (var dto in validVideos)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var videoId = dto.VideoId.Trim();

            if (existingVideos.TryGetValue(videoId, out var existing))
            {
                // Update metadata while preserving the existing record.
                MapVideo(existing, dto);
                existing.YouTubeChannelProfileId = channelProfile.Id;

                updatedRecords++;
            }
            else
            {
                // Create a new record linked to this channel profile.
                var video = new YouTubeVideo
                {
                    VideoId = videoId,
                    YouTubeChannelProfileId = channelProfile.Id
                };

                MapVideo(video, dto);

                _dbContext.YouTubeVideos.Add(video);

                insertedRecords++;
            }

            affectedRecords++;
        }

        // Save all inserts and updates together.
        await _dbContext.SaveChangesAsync(cancellationToken);

        return (insertedRecords, updatedRecords);
    }

    /// <summary>
    /// Maps extracted video metadata to the database entity.
    /// Keeping mapping in one method makes future field additions easier.
    /// </summary>
    private static void MapVideo(
        YouTubeVideo entity,
        YouTubeVideoDTO dto)
    {
        entity.Title = dto.Title;
        entity.Description = dto.Description;
        entity.VideoUrl = dto.VideoUrl;
        entity.ThumbnailUrl = dto.ThumbnailUrl;
        entity.PublishedAt = dto.PublishedAt;
        entity.Duration = dto.Duration;
        entity.IsShort = dto.IsShort;
        entity.TotalViews = dto.TotalViews;
    }
}
