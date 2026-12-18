
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SocialWebIntelligence.Core.Entities;
using SocialWebIntelligence.Infrastructure.Data;
using SocialWebIntelligence.Infrastructure.Identity;
using SocialWebIntelligence.Web.ViewModels.CompetitorPrice;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace SocialWebIntelligence.Web.Controllers;

/// <summary>
/// Manages competitor companies for authenticated client users.
/// All competitor queries are restricted to the current user's ClientId.
/// </summary>
[Authorize]
public class CompetitorPriceController : Controller
{
    private readonly SocialWebIntelligenceDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public CompetitorPriceController(
        SocialWebIntelligenceDbContext context,
        UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }


    /// <summary>
    /// Displays competitors.
    /// PlatformAdmin can see all clients' competitors.
    /// ClientAdmin and ClientViewer can see only their own client's records.
    /// </summary>
    [Authorize(Roles = "PlatformAdmin,ClientAdmin,ClientViewer")]
    public async Task<IActionResult> Index()
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
            return Challenge();

        bool isPlatformAdmin = User.IsInRole("PlatformAdmin");

        // Start with all competitors.
        var query = _context.Competitors
            .AsNoTracking()
            .AsQueryable();

        // Restrict normal client users to their own tenant.
        if (!isPlatformAdmin)
        {
            if (user.ClientId == null)
                return Forbid();

            int clientId = user.ClientId.Value;

            query = query.Where(x => x.ClientId == clientId);
        }

        var competitors = await query
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => new CompetitorListItemViewModel
            {
                Id = x.Id,
                CompanyName = x.CompanyName,
                Description = x.Description,
                IsActive = x.IsActive,
                CreatedAt = x.CreatedAt,
                WebsiteCount = x.Websites.Count()
            })
            .ToListAsync();

        ViewData["ModuleName"] = "Competitor Price Intelligence";

        return View(competitors);
    }


    /// <summary>
    /// Displays the form for registering a new competitor.
    /// Only client administrators can add competitors.
    /// </summary>
    //[Authorize(Roles = "PlatformAdmin,ClientAdmin")]
    //[HttpGet]
    //public IActionResult Create()
    //{
    //    ViewData["ModuleName"] = "Competitor Price Intelligence";

    //    return View(new CompetitorCreateViewModel());
    //}


    [Authorize(Roles = "PlatformAdmin,ClientAdmin")]
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        ViewData["ModuleName"] = "Competitor Price Intelligence";

        var model = new CompetitorCreateViewModel();

        // PlatformAdmin must select which client owns the competitor.
        if (User.IsInRole("PlatformAdmin"))
        {
            await LoadClientsAsync();
        }

        return View(model);
    }


    /// <summary>
    /// Saves a new competitor under the authenticated client's ownership.
    /// ClientId is always obtained from the logged-in user.
    /// </summary>
    //[Authorize(Roles = "PlatformAdmin,ClientAdmin")]
    //[HttpPost]
    //[ValidateAntiForgeryToken]
    //public async Task<IActionResult> Create(
    //    CompetitorCreateViewModel model)
    //{
    //    ViewData["ModuleName"] = "Competitor Price Intelligence";

    //    if (!ModelState.IsValid)
    //        return View(model);

    //    var user = await _userManager.GetUserAsync(User);

    //    if (user?.ClientId == null)
    //        return Forbid();

    //    int clientId = user.ClientId.Value;

    //    string companyName = model.CompanyName.Trim();

    //    // Check for an existing competitor with the same name
    //    // under the current client.
    //    bool alreadyExists = await _context.Competitors
    //        .AnyAsync(x =>
    //            x.ClientId == clientId &&
    //            x.CompanyName == companyName);

    //    if (alreadyExists)
    //    {
    //        ModelState.AddModelError(
    //            nameof(model.CompanyName),
    //            "This competitor is already registered.");

    //        return View(model);
    //    }

    //    var competitor = new Competitor
    //    {
    //        ClientId = clientId,
    //        CompanyName = companyName,
    //        Description = model.Description?.Trim(),
    //        IsActive = model.IsActive,
    //        CreatedAt = DateTime.UtcNow
    //    };

    //    _context.Competitors.Add(competitor);

    //    await _context.SaveChangesAsync();

    //    TempData["SuccessMessage"] =
    //        "Competitor registered successfully.";

    //    return RedirectToAction(nameof(Index));
    //}


    [Authorize(Roles = "PlatformAdmin,ClientAdmin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        CompetitorCreateViewModel model)
    {
        ViewData["ModuleName"] = "Competitor Price Intelligence";

        var user = await _userManager.GetUserAsync(User);

        if (user == null)
            return Challenge();

        int clientId;

        if (User.IsInRole("PlatformAdmin"))
        {
            // PlatformAdmin selects the client who owns this competitor.
            if (model.ClientId == null)
            {
                ModelState.AddModelError(
                    nameof(model.ClientId),
                    "Please select a client.");

                await LoadClientsAsync();
                return View(model);
            }

            clientId = model.ClientId.Value;

            // Verify that the selected client actually exists.
            bool clientExists = await _context.Clients
                .AnyAsync(x => x.Id == clientId);

            if (!clientExists)
            {
                ModelState.AddModelError(
                    nameof(model.ClientId),
                    "Selected client does not exist.");

                await LoadClientsAsync();
                return View(model);
            }
        }
        else
        {
            // ClientAdmin can only create competitors under their own client.
            if (user.ClientId == null)
                return Forbid();

            clientId = user.ClientId.Value;
        }

        if (!ModelState.IsValid)
        {
            if (User.IsInRole("PlatformAdmin"))
                await LoadClientsAsync();

            return View(model);
        }

        string companyName = model.CompanyName.Trim();

        bool alreadyExists = await _context.Competitors
            .AnyAsync(x =>
                x.ClientId == clientId &&
                x.CompanyName == companyName);

        if (alreadyExists)
        {
            ModelState.AddModelError(
                nameof(model.CompanyName),
                "This competitor is already registered.");

            if (User.IsInRole("PlatformAdmin"))
                await LoadClientsAsync();

            return View(model);
        }

        var competitor = new Competitor
        {
            ClientId = clientId,
            CompanyName = companyName,
            Description = model.Description?.Trim(),
            IsActive = model.IsActive,
            CreatedAt = DateTime.UtcNow
        };

        _context.Competitors.Add(competitor);

        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] =
            "Competitor registered successfully.";

        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Loads available clients for PlatformAdmin selection.
    /// </summary>
    private async Task LoadClientsAsync()
    {
        ViewBag.Clients = new SelectList(
            await _context.Clients
                .AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.CompanyName)
                .ToListAsync(),
            "Id",
            "CompanyName");
    }



    /// <summary>
    /// Displays all websites registered under a competitor.
    /// PlatformAdmin can view every client; client users can only
    /// view websites belonging to their assigned client.
    /// </summary>
    [Authorize(Roles = "PlatformAdmin,ClientAdmin,ClientViewer")]
    [HttpGet]
    public async Task<IActionResult> Websites(int competitorId)
    {
        var competitor = await GetAccessibleCompetitorAsync(competitorId);

        if (competitor == null)
            return NotFound();

        var model = new CompetitorWebsiteListViewModel
        {
            CompetitorId = competitor.Id,
            CompetitorName = competitor.CompanyName,
            Websites = competitor.Websites
                .OrderBy(x => x.WebsiteName)
                .Select(x => new CompetitorWebsiteItemViewModel
                {
                    Id = x.Id,
                    WebsiteName = x.WebsiteName,
                    Url = x.Url,
                    IsActive = x.IsActive,
                    CreatedAt = x.CreatedAt,
                    LastCollectedAt = x.LastCollectedAt
                })
                .ToList()
        };

        ViewData["ModuleName"] = "Competitor Price Intelligence";

        return View(model);
    }

    /// <summary>
    /// Displays the form for adding a website to a competitor.
    /// </summary>
    [Authorize(Roles = "PlatformAdmin,ClientAdmin")]
    [HttpGet]
    public async Task<IActionResult> AddWebsite(int competitorId)
    {
        var competitor = await GetAccessibleCompetitorAsync(competitorId);

        if (competitor == null)
            return NotFound();

        ViewData["ModuleName"] = "Competitor Price Intelligence";
        ViewBag.CompetitorName = competitor.CompanyName;

        return View(new CompetitorWebsiteCreateViewModel
        {
            CompetitorId = competitor.Id
        });
    }

    /// <summary>
    /// Registers a new website under the selected competitor.
    /// Ownership is verified through the competitor record.
    /// </summary>
    [Authorize(Roles = "PlatformAdmin,ClientAdmin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddWebsite(
        CompetitorWebsiteCreateViewModel model)
    {
        ViewData["ModuleName"] = "Competitor Price Intelligence";

        var competitor = await GetAccessibleCompetitorAsync(
            model.CompetitorId);

        if (competitor == null)
            return NotFound();

        ViewBag.CompetitorName = competitor.CompanyName;

        // Normalize the URL to avoid simple duplicate variations.
        string normalizedUrl = model.Url.Trim().TrimEnd('/');

        // Accept only absolute HTTP or HTTPS website URLs.
        bool validUrl = Uri.TryCreate(
            normalizedUrl,
            UriKind.Absolute,
            out var parsedUri)
            && (parsedUri.Scheme == Uri.UriSchemeHttp
                || parsedUri.Scheme == Uri.UriSchemeHttps);

        if (!validUrl)
        {
            ModelState.AddModelError(
                nameof(model.Url),
                "Only valid HTTP or HTTPS website URLs are supported.");
        }

        if (!ModelState.IsValid)
            return View(model);

        // Prevent the same website from being registered twice
        // under the same competitor.
        bool alreadyExists = await _context.CompetitorWebsites
            .AnyAsync(x =>
                x.CompetitorId == competitor.Id &&
                x.Url == normalizedUrl);

        if (alreadyExists)
        {
            ModelState.AddModelError(
                nameof(model.Url),
                "This website is already registered.");

            return View(model);
        }

        var website = new CompetitorWebsite
        {
            CompetitorId = competitor.Id,
            WebsiteName = model.WebsiteName.Trim(),
            Url = normalizedUrl,
            IsActive = model.IsActive,
            CreatedAt = DateTime.UtcNow
        };

        _context.CompetitorWebsites.Add(website);

        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] =
            "Competitor website registered successfully.";

        return RedirectToAction(
            nameof(Websites),
            new { competitorId = competitor.Id });
    }

    /// <summary>
    /// Enables or disables monitoring for an individual website.
    /// Only administrators can change monitoring status.
    /// </summary>
    [Authorize(Roles = "PlatformAdmin,ClientAdmin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleWebsite(int id)
    {
        var website = await _context.CompetitorWebsites
            .Include(x => x.Competitor)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (website == null || website.Competitor == null)
            return NotFound();

        // Verify that the current user can manage the owning competitor.
        var accessibleCompetitor = await GetAccessibleCompetitorAsync(
            website.CompetitorId);

        if (accessibleCompetitor == null)
            return NotFound();

        website.IsActive = !website.IsActive;

        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = website.IsActive
            ? "Website monitoring enabled."
            : "Website monitoring disabled.";

        return RedirectToAction(
            nameof(Websites),
            new { competitorId = website.CompetitorId });
    }

    /// <summary>
    /// Retrieves a competitor only when the current user
    /// is authorized to access its tenant.
    /// PlatformAdmin can access all competitors.
    /// Client users are restricted to their own ClientId.
    /// </summary>
    private async Task<Competitor?> GetAccessibleCompetitorAsync(
        int competitorId)
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
            return null;

        var query = _context.Competitors
            .Include(x => x.Websites)
            .AsQueryable();

        if (!User.IsInRole("PlatformAdmin"))
        {
            if (user.ClientId == null)
                return null;

            int clientId = user.ClientId.Value;

            query = query.Where(x => x.ClientId == clientId);
        }

        return await query.FirstOrDefaultAsync(
            x => x.Id == competitorId);
    }

}
