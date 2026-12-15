
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SocialWebIntelligence.Infrastructure.Data;
using SocialWebIntelligence.Web.ViewModels;
using System.Security.Claims;

namespace SocialWebIntelligence.Web.Controllers;

[Authorize]
public class DashboardController : Controller
{
    private readonly SocialWebIntelligenceDbContext _context;

    public DashboardController(SocialWebIntelligenceDbContext context)
    {
        _context = context;
    }

    private int? CurrentClientId =>
        int.TryParse(User.FindFirstValue("ClientId"), out var clientId)
            ? clientId
            : null;

    private bool IsPlatformAdmin => User.IsInRole("PlatformAdmin");

    public async Task<IActionResult> Index(
        CancellationToken cancellationToken)
    {

        ViewData["ModuleName"] = "Platform Overview";


        if (!IsPlatformAdmin && !CurrentClientId.HasValue)
            return Forbid();

        var sourcesQuery = _context.MonitoredSources.AsQueryable();

        if (!IsPlatformAdmin)
        {
            sourcesQuery = sourcesQuery.Where(
                x => x.ClientId == CurrentClientId!.Value);
        }

        var collectionsQuery = _context.WebsiteCollections
            .Where(collection =>
                sourcesQuery.Any(source =>
                    source.Id == collection.MonitoredSourceId));

        var model = new PlatformDashboardViewModel
        {
            WebsiteMonitoredCompanies =
                await sourcesQuery.CountAsync(cancellationToken),

            WebsiteCollections =
                await collectionsQuery.CountAsync(cancellationToken),

            WebsiteDetectedChanges = await (
                from change in _context.WebsiteCollectionChanges
                join collection in collectionsQuery
                    on change.WebsiteCollectionId equals collection.Id
                select change
            ).CountAsync(cancellationToken),

            // These modules have not implemented data collection yet.
            ConnectedSocialAccounts = 0,
            MonitoredSocialProfiles = 0,
            TrackedProducts = 0,
            ActiveAutomations = 0
        };

        model.Modules = new List<PlatformModuleOverview>
        {
            new()
            {
                Name = "Website Intelligence",
                Description = "Website discovery, monitoring and change detection.",
                Status = "Available",
                Icon = "globe"
            },
            new()
            {
                Name = "Social Media Intelligence",
                Description = "Social accounts, monitoring and publishing.",
                Status = "In Development",
                Icon = "share-2"
            },
            new()
            {
                Name = "Competitor Price Intelligence",
                Description = "Competitor products and price monitoring.",
                Status = "Planned",
                Icon = "tags"
            },
            new()
            {
                Name = "Sports Intelligence",
                Description = "Sports data collection and performance analysis.",
                Status = "Planned",
                Icon = "activity"
            },
            new()
            {
                Name = "Workflow Automation",
                Description = "Automated tasks, schedules and workflows.",
                Status = "Planned",
                Icon = "workflow"
            }
        };

        return View(model);
    }
}
