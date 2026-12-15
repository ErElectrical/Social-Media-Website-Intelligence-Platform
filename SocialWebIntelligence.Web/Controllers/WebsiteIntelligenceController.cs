using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SocialWebIntelligence.Infrastructure.Data;
using SocialWebIntelligence.Web.ViewModels;
using Microsoft.AspNetCore.Authentication;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

namespace SocialWebIntelligence.Web.Controllers
{

    [Authorize]
    public class WebsiteIntelligenceController : Controller
    {
        private readonly SocialWebIntelligenceDbContext _context;

        public WebsiteIntelligenceController(SocialWebIntelligenceDbContext context)
        {
            _context = context;
        }

        private int? CurrentClientId =>
        int.TryParse(
            User.FindFirstValue("ClientId"),
            out var clientId)
            ? clientId
            : null;

        private bool IsPlatformAdmin =>
            User.IsInRole("PlatformAdmin");

        public async Task<IActionResult> Index(CancellationToken cancellationToken)
        {
            // Capture the current UTC date once so all dashboard calculations
            // use the same reporting window.

            //return Content("Website Intelligence Controller is working.");

            ViewData["ModuleName"] = "Website Intelligence";


            var today = DateTime.UtcNow.Date;
            var activityStartDate = today.AddDays(-6);

            // PlatformAdmin can see all clients.
            // Other authenticated users must have a valid ClientId claim.
            if (!IsPlatformAdmin && !CurrentClientId.HasValue)
            {
                return Forbid();
            }

            var sourcesQuery = _context.MonitoredSources.AsQueryable();

            if (!IsPlatformAdmin)
            {
                sourcesQuery = sourcesQuery.Where(
                    x => x.ClientId == CurrentClientId!.Value);
            }

            // Restrict collection snapshots through their parent monitored source.
            var collectionsQuery = _context.WebsiteCollections
                .Where(collection =>
                    sourcesQuery.Any(source =>
                        source.Id == collection.MonitoredSourceId));

            var model = new DashboardViewModel
            {
                // Count all registered companies, including inactive sources.
                //TotalCompanies = await _context.MonitoredSources
                //    .CountAsync(cancellationToken),

                TotalCompanies = await sourcesQuery.CountAsync(cancellationToken),

                // Only active sources are included in this KPI.
                //ActiveCompanies = await _context.MonitoredSources
                //    .CountAsync(x => x.IsActive, cancellationToken),

                ActiveCompanies = await sourcesQuery.CountAsync(x => x.IsActive, cancellationToken),

                // These are saved collection snapshots, not unique discovered URLs.
                TotalCollections = await collectionsQuery
                                    .CountAsync(cancellationToken),

                // Each record represents a detected field-level change.
                TotalChanges = await (
                    from change in _context.WebsiteCollectionChanges
                    join collection in collectionsQuery
                        on change.WebsiteCollectionId equals collection.Id
                    select change
                ).CountAsync(cancellationToken)


            };

            model.MonitoredSources = await sourcesQuery
                .OrderByDescending(x => x.LastCollectedAt)
                .ThenByDescending(x => x.CreatedAt)
                .Take(8)
                .Select(x => new MonitoredSourceOverview
                {
                    Id = x.Id,
                    CompanyName = x.CompanyName,
                    Url = x.Url,
                    Platform = x.Platform.ToString(),
                    IsActive = x.IsActive,
                    LastCollectedAt = x.LastCollectedAt
                }).ToListAsync(cancellationToken);

            // Load collection timestamps for the last seven calendar days.
            // Grouping in memory avoids relying on provider-specific date
            // translation when using MariaDB through EF Core.
            var collectionDates = await collectionsQuery
                .Where(x => x.CollectedAt >= activityStartDate &&
                            x.CollectedAt < today.AddDays(1))
                .Select(x => x.CollectedAt)
                .ToListAsync(cancellationToken);

            // Include days with zero collections so the chart always has
            // seven consecutive dates.
            model.CollectionActivity = Enumerable
                .Range(0, 7)
                .Select(offset =>
                {
                    var date = activityStartDate.AddDays(offset);

                    return new DailyCollectionActivity
                    {
                        Date = date,
                        CollectionCount = collectionDates.Count(
                            collectedAt => collectedAt.Date == date)
                    };
                })
                .ToList();

            // Join changes to their collection snapshots and monitored sources
            // to show which company and page experienced each change.

            var recentChangesQuery =
                    from change in _context.WebsiteCollectionChanges
                    join collection in _context.WebsiteCollections
                        on change.WebsiteCollectionId equals collection.Id
                    join source in _context.MonitoredSources
                        on collection.MonitoredSourceId equals source.Id
                    where sourcesQuery.Any(
                        allowedSource => allowedSource.Id == source.Id)
                    orderby change.DetectedAt descending
                    select new RecentWebsiteChange
                    {
                        CompanyName = source.CompanyName,
                        PageTitle = collection.PageTitle ?? collection.PageUrl,
                        Field = change.Field,
                        ChangeType = change.ChangeType,
                        DetectedAt = change.DetectedAt
                    };
            model.RecentChanges = await recentChangesQuery
                                 .Take(10)
                                 .ToListAsync(cancellationToken);

            // Load the latest website collection activity.
            // The collectionsQuery already enforces tenant isolation.
            model.RecentCollections = await (
                from collection in collectionsQuery
                join source in sourcesQuery
                    on collection.MonitoredSourceId equals source.Id
                orderby collection.CollectedAt descending
                select new RecentCollectionActivity
                {
                    CompanyName = source.CompanyName,
                    PageTitle = collection.PageTitle ?? collection.PageUrl,
                    PageUrl = collection.PageUrl,
                    PageType = collection.PageType,
                    CollectedAt = collection.CollectedAt,
                    IsSuccessful = collection.IsSuccessful,
                    HttpStatusCode = collection.HttpStatusCode,
                    ErrorMessage = collection.ErrorMessage
                })
                .Take(10)
                .ToListAsync(cancellationToken);

            // Collection health reporting window.
            var healthCheckTime = DateTime.UtcNow.AddHours(-24);

            // Active sources that have never been collected.
            model.NeverCollected = await sourcesQuery
                .CountAsync(
                    x => x.IsActive && x.LastCollectedAt == null,
                    cancellationToken);

            // Active sources collected within the last 24 hours.
            model.RecentlyCollected = await sourcesQuery
                .CountAsync(
                    x => x.IsActive &&
                         x.LastCollectedAt >= healthCheckTime,
                    cancellationToken);

            // Active sources not collected within the last 24 hours.
            model.Overdue = await sourcesQuery
                .CountAsync(
                    x => x.IsActive &&
                         (x.LastCollectedAt == null ||
                          x.LastCollectedAt < healthCheckTime),
                    cancellationToken);

            // Sources currently inactive.
            model.InactiveSources = await sourcesQuery
                .CountAsync(
                    x => !x.IsActive,
                    cancellationToken);

            return View(model);
        }
    }
}
