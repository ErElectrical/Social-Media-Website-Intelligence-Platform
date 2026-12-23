
using SocialWebIntelligence.Core.Entities;
using SocialWebIntelligence.Infrastructure.Data;

namespace SocialWebIntelligence.Infrastructure.Collectors.Websites;

/// <summary>
/// Persists the outcome of individual website collection attempts.
/// Each HTTP or Playwright attempt is stored separately to preserve
/// website accessibility history.
/// </summary>
public sealed class WebsiteCollectionAttemptService
{
    private readonly SocialWebIntelligenceDbContext _context;

    public WebsiteCollectionAttemptService(
        SocialWebIntelligenceDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Records one collection attempt, whether successful or unsuccessful.
    /// </summary>
    public async Task RecordAttemptAsync(
        int competitorWebsiteId,
        string collectionMethod,
        int? statusCode,
        string? finalUrl,
        string accessibilityStatus,
        string? failureReason,
        long responseTimeMs,
        CancellationToken cancellationToken = default)
    {
        if (competitorWebsiteId <= 0)
            throw new ArgumentOutOfRangeException(nameof(competitorWebsiteId));

        if (string.IsNullOrWhiteSpace(collectionMethod))
            throw new ArgumentException(
                "Collection method is required.",
                nameof(collectionMethod));

        if (string.IsNullOrWhiteSpace(accessibilityStatus))
            throw new ArgumentException(
                "Accessibility status is required.",
                nameof(accessibilityStatus));

        if (responseTimeMs < 0)
            throw new ArgumentOutOfRangeException(nameof(responseTimeMs));

        // Create a new record instead of updating an earlier attempt.
        var attempt = new WebsiteCollectionAttempt
        {
            CompetitorWebsiteId = competitorWebsiteId,
            CollectionMethod = collectionMethod,
            StatusCode = statusCode,
            FinalUrl = finalUrl,
            AccessibilityStatus = accessibilityStatus,
            FailureReason = failureReason,
            ResponseTimeMs = responseTimeMs,
            CollectedAt = DateTime.UtcNow
        };

        _context.WebsiteCollectionAttempts.Add(attempt);

        // Persist this attempt independently so failures are not lost.
        await _context.SaveChangesAsync(cancellationToken);
    }
}
