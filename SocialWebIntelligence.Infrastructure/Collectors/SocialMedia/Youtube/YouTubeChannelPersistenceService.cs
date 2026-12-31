using Microsoft.EntityFrameworkCore;
using SocialWebIntelligence.Core.DTOs;
using SocialWebIntelligence.Core.Entities;
using SocialWebIntelligence.Infrastructure.Data;

namespace SocialWebIntelligence.Infrastructure.Services.SocialMedia.YouTube;

/// <summary>
/// Handles persistence of extracted YouTube channel profile information.
///
/// RESPONSIBILITIES:
/// - Create a profile when a channel is collected for the first time.
/// - Update the existing profile during subsequent collections.
/// - Synchronize the registered social media account with the extracted
///   YouTube channel identity.
/// 
/// This service does not perform browser automation or HTML extraction.
/// Those responsibilities remain in their respective services.
/// </summary>
public class YouTubeChannelPersistenceService
{
    private readonly SocialWebIntelligenceDbContext _dbContext;

    /// <summary>
    /// Receives the application's database context through dependency injection.
    /// This service should be registered as Scoped because DbContext is Scoped.
    /// </summary>
    public YouTubeChannelPersistenceService(
        SocialWebIntelligenceDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <summary>
    /// Saves a newly extracted channel profile or updates its existing record.
    ///
    /// The account must already have been retrieved using the controller's
    /// tenant-aware query. This prevents the persistence operation from
    /// independently trusting an arbitrary account ID.
    /// </summary>
    public async Task<YouTubeChannelProfile> SaveAsync(
        SocialMediaAccount account,
        YouTubeChannelProfileDto profileDto,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(profileDto);

        // This service is specifically responsible for YouTube profiles.
        if (!string.Equals(
                account.Platform,
                "YouTube",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "YouTube profile data can only be saved for YouTube accounts.");
        }

        // A channel ID is the stable platform identity used to associate
        // the collected profile with the actual YouTube channel.
        if (string.IsNullOrWhiteSpace(profileDto.ChannelId))
        {
            throw new InvalidOperationException(
                "The extracted YouTube channel ID is missing.");
        }

        if (string.IsNullOrWhiteSpace(profileDto.ChannelName))
        {
            throw new InvalidOperationException(
                "The extracted YouTube channel name is missing.");
        }

        // Find the existing profile for this registered social media account.
        // The unique index on SocialMediaAccountId also protects against
        // accidental duplicate profiles at the database level.
        var profile = await _dbContext.YouTubeChannelProfiles
            .FirstOrDefaultAsync(
                x => x.SocialMediaAccountId == account.Id,
                cancellationToken);

        var isNewProfile = profile == null;

        if (isNewProfile)
        {
            // First successful collection for this registered account.
            profile = new YouTubeChannelProfile
            {
                SocialMediaAccountId = account.Id
            };

            _dbContext.YouTubeChannelProfiles.Add(profile);
        }

        // Update the collected channel information.
        // Nullable values are allowed because YouTube may not expose
        // every field on every channel page.
        profile!.ChannelId = profileDto.ChannelId;
        profile.ChannelName = profileDto.ChannelName;
        profile.Handle = profileDto.Handle;
        profile.ChannelUrl = profileDto.ChannelUrl;
        profile.Description = profileDto.Description;
        profile.ProfileImageUrl = profileDto.ProfileImageUrl;
        profile.BannerImageUrl = profileDto.BannerImageUrl;

        profile.SubscriberCount = profileDto.SubscriberCount;
        profile.SubscriberCountDisplay = profileDto.SubscriberCountDisplay;

        profile.VideoCount = profileDto.VideoCount;
        profile.VideoCountDisplay = profileDto.VideoCountDisplay;

        profile.TotalViews = profileDto.TotalViews;

        // Store the collection time in UTC so records can be compared
        // consistently across clients and server time zones.
        profile.LastCollectedAt = DateTime.UtcNow;

        // Synchronize the registered account's platform identity.
        // AccountName becomes the latest extracted channel name.
        account.PlatformAccountId = profileDto.ChannelId;
        account.AccountName = profileDto.ChannelName;
        account.LastSyncedAt = profile.LastCollectedAt;

        await _dbContext.SaveChangesAsync(cancellationToken);

        return profile;
    }
}