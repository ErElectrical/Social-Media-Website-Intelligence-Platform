
using Microsoft.EntityFrameworkCore;
using SocialWebIntelligence.Core.Entities;
using SocialWebIntelligence.Infrastructure.Collectors.Websites;
using SocialWebIntelligence.Infrastructure.Data;

namespace SocialWebIntelligence.Worker;

/// <summary>
/// Background Worker responsible for executing scheduled data collection
/// tasks in the SocialWebIntelligence platform.
///
/// It periodically retrieves eligible monitored website sources,
/// collects contact information, persists the extracted data,
/// and tracks collection activity.
///
/// The Worker runs independently of the ASP.NET Core MVC application
/// using the .NET BackgroundService lifecycle.
/// </summary>
public class Worker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<Worker> _logger;
    private readonly IConfiguration _configuration;

    public Worker(
        IServiceScopeFactory scopeFactory,
        ILogger<Worker> logger,
        IConfiguration configuration)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _configuration = configuration;
    }

    /// <summary>
    /// Main background execution loop.
    /// Runs a collection cycle, waits for the configured interval,
    /// and then starts the next cycle.
    /// </summary>
    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        // Read the collection frequency from Worker configuration.
        // Default to 6 hours if the setting is not provided.
        int intervalMinutes = _configuration.GetValue<int?>(
            "Worker:CollectionIntervalMinutes") ?? 360;

        if (intervalMinutes <= 0)
        {
            throw new InvalidOperationException(
                "Worker:CollectionIntervalMinutes must be greater than zero.");
        }

        TimeSpan collectionInterval =
            TimeSpan.FromMinutes(intervalMinutes);

        _logger.LogInformation(
            "Website collection worker started. Collection interval: {Interval}",
            collectionInterval);

        // Continue running until the application requests cancellation.
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                _logger.LogInformation(
                    "Starting website collection cycle at {Time}.",
                    DateTimeOffset.Now);

                // Execute one complete collection cycle.
                await RunCollectionCycleAsync(stoppingToken);

                _logger.LogInformation(
                    "Website collection cycle completed.");
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                // Normal application shutdown.
                break;
            }
            catch (Exception ex)
            {
                // An unexpected cycle-level error should not permanently
                // terminate the background service.
                _logger.LogError(
                    ex,
                    "An unexpected error occurred during the collection cycle.");
            }

            try
            {
                // Wait after completing the current cycle.
                // Cancellation allows the application to shut down promptly.
                _logger.LogInformation(
                    "Next collection cycle will start after {Interval}.",
                    collectionInterval);

                await Task.Delay(
                    collectionInterval,
                    stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                // Stop waiting when the application is shutting down.
                break;
            }
        }

        _logger.LogInformation(
            "Website collection worker stopped.");
    }

    /// <summary>
    /// Retrieves eligible website sources and processes them individually.
    /// </summary>
    private async Task RunCollectionCycleAsync(
        CancellationToken stoppingToken)
    {
        // Calculate the earliest time a source must have been attempted
        // to become eligible for another collection.
        int intervalMinutes = _configuration.GetValue<int?>(
            "Worker:CollectionIntervalMinutes") ?? 360;

        DateTime eligibilityCutoff =
            DateTime.UtcNow.AddMinutes(-intervalMinutes);

        // Create a scope for retrieving eligible sources from the database.
        using var scope = _scopeFactory.CreateScope();

        var dbContext = scope.ServiceProvider
            .GetRequiredService<SocialWebIntelligenceDbContext>();

        // Retrieve active website sources that:
        // 1. Have never been attempted, or
        // 2. Were last attempted before the eligibility cutoff.
        //
        // AsNoTracking is used because this query only retrieves source
        // information and does not modify these entities.
        var sources = await dbContext.MonitoredSources
            .AsNoTracking()
            .Where(source =>
                source.IsActive &&
                source.Platform == SourcePlatform.Website &&
                (
                    source.LastAttemptedAt == null ||
                    source.LastAttemptedAt <= eligibilityCutoff
                ))
            .OrderBy(source => source.LastAttemptedAt)
            .Select(source => new
            {
                source.Id,
                source.CompanyName,
                source.Url
            })
            .ToListAsync(stoppingToken);

        _logger.LogInformation(
            "Found {Count} eligible website sources.",
            sources.Count);

        // Process each eligible website independently.
        foreach (var source in sources)
        {
            stoppingToken.ThrowIfCancellationRequested();

            try
            {
                // Create an independent scope for each website.
                // This ensures that scoped services and DbContext instances
                // are not shared between different collection operations.
                using var sourceScope = _scopeFactory.CreateScope();

                var sourceDb = sourceScope.ServiceProvider
                    .GetRequiredService<SocialWebIntelligenceDbContext>();

                var contactService = sourceScope.ServiceProvider
                    .GetRequiredService<WebsiteContactCollectionService>();

                var persistenceService = sourceScope.ServiceProvider
                    .GetRequiredService<WebsiteCollectionPersistenceService>();

                // -------------------------------------------------
                // STEP 1: MARK THE COLLECTION ATTEMPT
                // -------------------------------------------------

                // Update LastAttemptedAt before making the HTTP request.
                // This records unsuccessful attempts too, preventing
                // websites without Contact pages from being retried
                // continuously.
                var monitoredSource = await sourceDb.MonitoredSources
                    .FirstOrDefaultAsync(
                        item => item.Id == source.Id,
                        stoppingToken);

                // The source may have been deleted or deactivated
                // since the eligible source list was retrieved.
                if (monitoredSource == null || !monitoredSource.IsActive)
                {
                    _logger.LogInformation(
                        "Skipping unavailable or inactive source: {Company}",
                        source.CompanyName);

                    continue;
                }

                monitoredSource.LastAttemptedAt = DateTime.UtcNow;

                await sourceDb.SaveChangesAsync(stoppingToken);

                _logger.LogInformation(
                    "Starting collection for {Company}: {Url}",
                    source.CompanyName,
                    source.Url);

                // -------------------------------------------------
                // STEP 2: COLLECT CONTACT INFORMATION
                // -------------------------------------------------

                // Discover the Contact page and extract its information
                // using the existing collection service.
                var collectionResult = await contactService.CollectAsync(
                    source.Url,
                    stoppingToken);

                // A null result means no Contact page was discovered.
                // LastAttemptedAt has already been updated, so this
                // source will be eligible again after the interval.
                if (collectionResult == null)
                {
                    _logger.LogWarning(
                        "No Contact page found for {Company}: {Url}",
                        source.CompanyName,
                        source.Url);

                    continue;
                }

                // -------------------------------------------------
                // STEP 3: PERSIST COLLECTION RESULTS
                // -------------------------------------------------

                // Save the collection, compare it with previous data,
                // and record any detected contact information changes.
                var saveResult = await persistenceService.SaveAsync(
                    source.Id,
                    collectionResult,
                    stoppingToken);

                // -------------------------------------------------
                // STEP 4: UPDATE LAST SUCCESSFUL COLLECTION TIME
                // -------------------------------------------------

                // Only update LastCollectedAt after successful collection
                // and persistence. It is intentionally different from
                // LastAttemptedAt.
                monitoredSource.LastCollectedAt = DateTime.UtcNow;

                await sourceDb.SaveChangesAsync(stoppingToken);

                _logger.LogInformation(
                    "Collection completed for {Company}. Status: {Status}",
                    source.CompanyName,
                    saveResult.Status);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                // Allow application shutdown to interrupt collection.
                throw;
            }
            catch (Exception ex)
            {
                // A failure for one website should not prevent the
                // remaining eligible websites from being processed.
                _logger.LogError(
                    ex,
                    "Collection failed for {Company}: {Url}",
                    source.CompanyName,
                    source.Url);
            }
        }
    }
}
