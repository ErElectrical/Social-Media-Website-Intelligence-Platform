
using SocialWebIntelligence.Core.DTOs;
using SocialWebIntelligence.Core.Entities;
using SocialWebIntelligence.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace SocialWebIntelligence.Infrastructure.Collectors.Websites;

/// <summary>
/// Persists news article snapshots and detects changes between collections.
/// Reuses the existing WebsiteCollection and WebsiteCollectionChange tables.
/// </summary>
public class NewsPagePersistenceService
{
    private readonly SocialWebIntelligenceDbContext _dbContext;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public NewsPagePersistenceService(
        SocialWebIntelligenceDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<WebsiteCollectionSaveResult> SaveAsync(
        int monitoredSourceId,
        NewsPageCollectionResult result,
        CancellationToken cancellationToken = default)
    {
        // Validate the incoming collection result.
        if (result == null)
            throw new ArgumentNullException(nameof(result));

        if (string.IsNullOrWhiteSpace(result.PageUrl))
            throw new ArgumentException("News page URL is required.");

        if (string.IsNullOrWhiteSpace(result.ContentHash))
            throw new ArgumentException("Content hash is required.");

        if (result.NewsInformation == null)
            throw new ArgumentException("News information is required.");

        // Ensure that the monitored source exists.
        bool sourceExists = await _dbContext.MonitoredSources
            .AnyAsync(x => x.Id == monitoredSourceId, cancellationToken);

        if (!sourceExists)
            throw new InvalidOperationException(
                $"Monitored source {monitoredSourceId} was not found.");

        // Find the latest successful collection of this exact news article.
        var previousCollection = await _dbContext.WebsiteCollections
            .Where(x =>
                x.MonitoredSourceId == monitoredSourceId &&
                x.PageType == "News" &&
                x.PageUrl == result.PageUrl &&
                x.IsSuccessful)
            .OrderByDescending(x => x.CollectedAt)
            .FirstOrDefaultAsync(cancellationToken);

        // If the content hash is unchanged, do not create another snapshot.
        if (previousCollection != null &&
            previousCollection.ContentHash == result.ContentHash)
        {
            return new WebsiteCollectionSaveResult
            {
                Collection = previousCollection,
                Status = WebsiteCollectionSaveStatus.Unchanged,
                Changes = new List<ContactInformationChange>()
            };
        }

        var changes = new List<ContactInformationChange>();

        // Compare the previous article with the newly extracted article.
        if (previousCollection != null)
        {
            var previousNews = JsonSerializer.Deserialize<NewsInformation>(
                previousCollection.ExtractedDataJson ?? "{}",
                JsonOptions) ?? new NewsInformation();

            CompareValue(changes, "Title",
                previousNews.Title, result.NewsInformation.Title);

            CompareValue(changes, "PublishedDate",
                previousNews.PublishedDate, result.NewsInformation.PublishedDate);

            CompareValue(changes, "Author",
                previousNews.Author, result.NewsInformation.Author);

            CompareValue(changes, "Description",
                previousNews.Description, result.NewsInformation.Description);

            CompareValue(changes, "Content",
                previousNews.Content, result.NewsInformation.Content);

            CompareValue(changes, "FeaturedImageUrl",
                previousNews.FeaturedImageUrl,
                result.NewsInformation.FeaturedImageUrl);
        }

        // Serialize the extracted news information for database storage.
        string extractedDataJson = JsonSerializer.Serialize(
            result.NewsInformation,
            JsonOptions);

        // Create a new snapshot.
        var collection = new WebsiteCollection
        {
            MonitoredSourceId = monitoredSourceId,
            PageUrl = result.PageUrl,
            PageTitle = result.PageTitle,
            PageType = "News",
            ExtractedDataJson = extractedDataJson,
            ContentHash = result.ContentHash,
            HttpStatusCode = result.HttpStatusCode,
            IsSuccessful = true,
            CollectedAt = DateTime.UtcNow
        };

        _dbContext.WebsiteCollections.Add(collection);

        // Save the snapshot first to obtain its database ID.
        await _dbContext.SaveChangesAsync(cancellationToken);

        // Save individual field changes against the new snapshot.
        foreach (var change in changes)
        {
            _dbContext.WebsiteCollectionChanges.Add(
                new WebsiteCollectionChange
                {
                    WebsiteCollectionId = collection.Id,
                    Field = change.Field,
                    ChangeType = change.ChangeType,
                    OldValue = change.OldValue,
                    NewValue = change.NewValue,
                    DetectedAt = DateTime.UtcNow
                });
        }

        if (changes.Count > 0)
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return new WebsiteCollectionSaveResult
        {
            Collection = collection,
            Status = previousCollection == null
                ? WebsiteCollectionSaveStatus.New
                : WebsiteCollectionSaveStatus.Changed,
            Changes = changes
        };
    }

    /// <summary>
    /// Compares two string values and records Added, Removed or Modified.
    /// </summary>
    private static void CompareValue(
        List<ContactInformationChange> changes,
        string field,
        string? oldValue,
        string? newValue)
    {
        if (string.Equals(oldValue, newValue, StringComparison.Ordinal))
            return;

        string changeType;

        if (string.IsNullOrWhiteSpace(oldValue))
            changeType = "Added";
        else if (string.IsNullOrWhiteSpace(newValue))
            changeType = "Removed";
        else
            changeType = "Modified";

        changes.Add(new ContactInformationChange
        {
            Field = field,
            ChangeType = changeType,
            OldValue = oldValue,
            NewValue = newValue
        });
    }
}
