
using Microsoft.EntityFrameworkCore;
using SocialWebIntelligence.Core.DTOs;
using SocialWebIntelligence.Core.Entities;
using SocialWebIntelligence.Infrastructure.Data;
using System.Text.Json;

namespace SocialWebIntelligence.Infrastructure.Collectors.Websites;

/// <summary>
/// Persists Products and Services page snapshots
/// and detects changes between successful collections.
/// </summary>
public class GeneralPagePersistenceService
{
    private readonly SocialWebIntelligenceDbContext _dbContext;

    public GeneralPagePersistenceService(
        SocialWebIntelligenceDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<WebsiteCollectionSaveResult> SaveAsync(
        int monitoredSourceId,
        GeneralPageCollectionResult result,
        string pageType,
        CancellationToken cancellationToken = default)
    {
        if (monitoredSourceId <= 0)
            throw new ArgumentException("Invalid monitored source ID.");

        ArgumentNullException.ThrowIfNull(result);

        if (string.IsNullOrWhiteSpace(result.PageUrl))
            throw new ArgumentException("Page URL is required.");

        if (string.IsNullOrWhiteSpace(result.ContentHash))
            throw new ArgumentException("Content hash is required.");

        ArgumentNullException.ThrowIfNull(result.Information);

        // Only allow the page types handled by this service.
        if (pageType != "Products" && pageType != "Services")
            throw new ArgumentException(
                "Page type must be Products or Services.",
                nameof(pageType));

        var sourceExists = await _dbContext.MonitoredSources
            .AnyAsync(
                x => x.Id == monitoredSourceId,
                cancellationToken);

        if (!sourceExists)
            throw new InvalidOperationException(
                "Monitored source not found.");

        // Retrieve the latest successful snapshot for this exact page.
        var previous = await _dbContext.WebsiteCollections
            .Where(x =>
                x.MonitoredSourceId == monitoredSourceId &&
                x.PageType == pageType &&
                x.PageUrl == result.PageUrl &&
                x.IsSuccessful)
            .OrderByDescending(x => x.CollectedAt)
            .ThenByDescending(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);

        var changes = new List<ContactInformationChange>();

        WebsiteCollectionSaveStatus status;

        if (previous == null)
        {
            status = WebsiteCollectionSaveStatus.New;
        }
        else if (string.Equals(
            previous.ContentHash,
            result.ContentHash,
            StringComparison.OrdinalIgnoreCase))
        {
            // Avoid duplicate snapshots when the extracted content is unchanged.
            return new WebsiteCollectionSaveResult
            {
                Collection = previous,
                Status = WebsiteCollectionSaveStatus.Unchanged
            };
        }
        else
        {
            status = WebsiteCollectionSaveStatus.Changed;

            var oldInformation =
                JsonSerializer.Deserialize<GeneralPageInformation>(
                    previous.ExtractedDataJson ?? "{}",
                    new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    }) ?? new GeneralPageInformation();

            // Compare individual fields to identify meaningful changes.
            CompareValue(
                "PageTitle",
                oldInformation.PageTitle,
                result.Information.PageTitle,
                changes);

            CompareValue(
                "MetaDescription",
                oldInformation.MetaDescription,
                result.Information.MetaDescription,
                changes);

            CompareValue(
                "MainHeading",
                oldInformation.MainHeading,
                result.Information.MainHeading,
                changes);

            CompareList(
                "Heading",
                oldInformation.Headings,
                result.Information.Headings,
                changes);

            CompareList(
                "DescriptionParagraph",
                oldInformation.DescriptionParagraphs,
                result.Information.DescriptionParagraphs,
                changes);

            CompareList(
                "ListItem",
                oldInformation.ListItems,
                result.Information.ListItems,
                changes);
        }

        var json = JsonSerializer.Serialize(
            result.Information,
            new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                WriteIndented = true
            });

        var collection = new WebsiteCollection
        {
            MonitoredSourceId = monitoredSourceId,
            PageUrl = result.PageUrl,
            PageTitle = result.PageTitle,
            PageType = pageType,
            ExtractedDataJson = json,
            ContentHash = result.ContentHash,
            HttpStatusCode = result.HttpStatusCode,
            IsSuccessful = true,
            CollectedAt = DateTime.UtcNow
        };

        _dbContext.WebsiteCollections.Add(collection);

        await _dbContext.SaveChangesAsync(cancellationToken);

        // Link every detected change to the newly created snapshot.
        if (changes.Count > 0)
        {
            var detectedAt = DateTime.UtcNow;

            var changeRecords = changes.Select(change =>
                new WebsiteCollectionChange
                {
                    WebsiteCollectionId = collection.Id,
                    Field = change.Field,
                    ChangeType = change.ChangeType,
                    OldValue = change.OldValue,
                    NewValue = change.NewValue,
                    DetectedAt = detectedAt
                });

            await _dbContext.WebsiteCollectionChanges.AddRangeAsync(
                changeRecords,
                cancellationToken);

            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return new WebsiteCollectionSaveResult
        {
            Collection = collection,
            Status = status,
            Changes = changes
        };
    }

    private static void CompareValue(
        string field,
        string? oldValue,
        string? newValue,
        List<ContactInformationChange> changes)
    {
        if (string.Equals(
            oldValue?.Trim(),
            newValue?.Trim(),
            StringComparison.OrdinalIgnoreCase))
            return;

        changes.Add(new ContactInformationChange
        {
            Field = field,
            ChangeType = "Modified",
            OldValue = oldValue,
            NewValue = newValue
        });
    }

    private static void CompareList(
        string field,
        List<string>? oldValues,
        List<string>? newValues,
        List<ContactInformationChange> changes)
    {
        var oldSet = new HashSet<string>(
            (oldValues ?? new List<string>())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim()),
            StringComparer.OrdinalIgnoreCase);

        var newSet = new HashSet<string>(
            (newValues ?? new List<string>())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim()),
            StringComparer.OrdinalIgnoreCase);

        foreach (var removed in oldSet.Except(newSet))
        {
            changes.Add(new ContactInformationChange
            {
                Field = field,
                ChangeType = "Removed",
                OldValue = removed
            });
        }

        foreach (var added in newSet.Except(oldSet))
        {
            changes.Add(new ContactInformationChange
            {
                Field = field,
                ChangeType = "Added",
                NewValue = added
            });
        }
    }
}
