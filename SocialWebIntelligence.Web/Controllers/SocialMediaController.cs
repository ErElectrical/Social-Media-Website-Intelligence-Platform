
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SocialWebIntelligence.Core.Entities;
using SocialWebIntelligence.Infrastructure.Data;
using SocialWebIntelligence.Infrastructure.Identity;
using SocialWebIntelligence.Web.ViewModels.SocialMedia;
using SocialWebIntelligence.Infrastructure.Collectors.SocialMedia.YouTube;
using SocialWebIntelligence.Core.DTOs;

namespace SocialWebIntelligence.Web.Controllers;

/// <summary>
/// Handles the Social Media Intelligence dashboard and account registration.
///
/// SECURITY:
/// Client users can only register accounts under their own ClientId.
/// PlatformAdmin can select the client that owns the registered account.
/// </summary>
[Authorize(Roles = "PlatformAdmin,ClientAdmin,ClientViewer")]
public class SocialMediaController : Controller
{
    private readonly SocialWebIntelligenceDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly YouTubeCdpBrowserProvider _youTubeBrowserProvider;
    private readonly IConfiguration _configuration;

    //public SocialMediaController(
    //    SocialWebIntelligenceDbContext context,
    //    UserManager<ApplicationUser> userManager)
    //{
    //    _context = context;
    //    _userManager = userManager;
    //}

    public SocialMediaController(
    SocialWebIntelligenceDbContext context,
    UserManager<ApplicationUser> userManager,
    YouTubeCdpBrowserProvider youTubeBrowserProvider,
    IConfiguration configuration)
    {
        _context = context;
        _userManager = userManager;
        _youTubeBrowserProvider = youTubeBrowserProvider;
        _configuration = configuration;
    }

    /// <summary>
    /// Displays the Social Media Intelligence dashboard.
    /// Dashboard data will be connected to registered accounts in a later step.
    /// </summary>

    /// <summary>
    /// Displays registered social media accounts on the dashboard.
    ///
    /// SECURITY:
    /// PlatformAdmin can view accounts across all clients.
    /// ClientAdmin and ClientViewer can only view their own client's accounts.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        ViewData["ModuleName"] = "Social Media Intelligence";

        var user = await _userManager.GetUserAsync(User);

        if (user == null)
            return Challenge();

        // Start with a read-only query because the dashboard does not
        // modify account records.
        var accountsQuery = _context.SocialMediaAccounts
            .AsNoTracking();

        // Apply tenant isolation for client users.
        // PlatformAdmin intentionally has cross-client visibility.
        if (!User.IsInRole("PlatformAdmin"))
        {
            if (user.ClientId == null)
                return Forbid();

            accountsQuery = accountsQuery
                .Where(x => x.ClientId == user.ClientId.Value);
        }

        // Project only the fields required by the dashboard.
        // Sensitive fields such as encrypted access tokens are never loaded.
        var accounts = await accountsQuery
            .OrderByDescending(x => x.ConnectedAt)
            .Select(x => new SocialMediaAccountListItemViewModel
            {
                Id = x.Id,
                Platform = x.Platform,
                AccountType = x.AccountType,
                AccountName = x.AccountName,
                ProfileUrl = x.ProfileUrl,
                IsActive = x.IsActive,
                ConnectedAt = x.ConnectedAt
            })
            .ToListAsync();

        var viewModel = new SocialMediaDashboardViewModel
        {
            Accounts = accounts
        };

        return View(viewModel);
    }

    /// <summary>
    /// Displays the social media account registration form.
    /// PlatformAdmin can select a client; ClientAdmin registers
    /// accounts for their own client.
    /// </summary>
    [Authorize(Roles = "PlatformAdmin,ClientAdmin")]
    [HttpGet]
    public async Task<IActionResult> Register()
    {
        ViewData["ModuleName"] = "Social Media Intelligence";

        if (User.IsInRole("PlatformAdmin"))
        {
            await LoadClientsAsync();
        }

        return View(new SocialMediaAccountRegisterViewModel());
    }

    /// <summary>
    /// Validates and saves a social media account.
    ///
    /// IMPORTANT:
    /// Registration stores the profile information only.
    /// It does not perform OAuth authorization or start data collection.
    /// </summary>
    [Authorize(Roles = "PlatformAdmin,ClientAdmin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(
        SocialMediaAccountRegisterViewModel model)
    {
        ViewData["ModuleName"] = "Social Media Intelligence";

        var user = await _userManager.GetUserAsync(User);

        if (user == null)
            return Challenge();

        // Resolve tenant ownership from the authenticated user.
        // Only PlatformAdmin is allowed to select another client.
        int clientId;

        if (User.IsInRole("PlatformAdmin"))
        {
            if (!model.ClientId.HasValue)
            {
                ModelState.AddModelError(
                    nameof(model.ClientId),
                    "Please select a client.");

                await LoadClientsAsync();
                return View(model);
            }

            clientId = model.ClientId.Value;

            // Never trust a client ID submitted by the browser.
            bool clientExists = await _context.Clients
                .AnyAsync(x => x.Id == clientId && x.IsActive);

            if (!clientExists)
            {
                ModelState.AddModelError(
                    nameof(model.ClientId),
                    "The selected client does not exist or is inactive.");

                await LoadClientsAsync();
                return View(model);
            }
        }
        else
        {
            if (user.ClientId == null)
                return Forbid();

            clientId = user.ClientId.Value;
        }

        // Accept only absolute HTTP and HTTPS profile URLs.
        // A valid URL annotation alone does not enforce these schemes.
        string submittedUrl = model.ProfileUrl?.Trim() ?? string.Empty;

        bool validUrl =
            Uri.TryCreate(submittedUrl, UriKind.Absolute, out var profileUri)
            && (profileUri.Scheme == Uri.UriSchemeHttp
                || profileUri.Scheme == Uri.UriSchemeHttps);

        if (!validUrl)
        {
            ModelState.AddModelError(
                nameof(model.ProfileUrl),
                "Enter a valid HTTP or HTTPS profile URL.");
        }

        if (!ModelState.IsValid)
        {
            if (User.IsInRole("PlatformAdmin"))
                await LoadClientsAsync();

            return View(model);
        }

        // Store a normalized URL to reduce duplicate registrations
        // caused by leading/trailing whitespace or a final slash.
        string normalizedUrl = profileUri!.AbsoluteUri.TrimEnd('/');

        // Prevent duplicate registrations for the same tenant/platform.
        bool alreadyExists = await _context.SocialMediaAccounts
            .AnyAsync(x =>
                x.ClientId == clientId &&
                x.Platform == model.Platform &&
                x.ProfileUrl == normalizedUrl);

        if (alreadyExists)
        {
            ModelState.AddModelError(
                nameof(model.ProfileUrl),
                "This profile is already registered for this platform.");

            if (User.IsInRole("PlatformAdmin"))
                await LoadClientsAsync();

            return View(model);
        }

        // Map validated form data to the database entity.
        // OAuth tokens and platform IDs remain null until a later
        // platform-specific authorization or identification step.
        var account = new SocialMediaAccount
        {
            ClientId = clientId,
            Platform = model.Platform,
            AccountType = model.AccountType,
            AccountName = model.AccountName.Trim(),
            ProfileUrl = normalizedUrl,
            Description = model.Description?.Trim(),
            PlatformAccountId = null,
            AccessTokenEncrypted = null,
            TokenExpiresAt = null,
            IsActive = true,
            ConnectedAt = DateTime.UtcNow
        };

        _context.SocialMediaAccounts.Add(account);

        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] =
            "Social media account registered successfully.";

        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Loads active clients for PlatformAdmin registration.
    /// Client users do not receive this selection list.
    /// </summary>
    /// 

    private async Task LoadClientsAsync()
    {
        var clients = await _context.Clients
            .AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.CompanyName)
            .ToListAsync();

        ViewBag.Clients = new SelectList(
            clients,
            "Id",
            "CompanyName");
    }


    /// <summary>
    /// Displays details of a registered social media account.
    ///
    /// SECURITY:
    /// PlatformAdmin can access accounts across all clients.
    /// ClientAdmin and ClientViewer can only access accounts
    /// belonging to their own client.
    ///
    /// FUTURE EXTENSION:
    /// This page will become the entry point for viewing collected
    /// channel information, videos, posts and collection history.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
            return Challenge();

        // Start with the requested account.
        var accountQuery = _context.SocialMediaAccounts
            .AsNoTracking()
            .Where(x => x.Id == id);

        // Enforce tenant isolation for client users.
        // PlatformAdmin is allowed to inspect accounts across clients.
        if (!User.IsInRole("PlatformAdmin"))
        {
            if (user.ClientId == null)
                return Forbid();

            accountQuery = accountQuery
                .Where(x => x.ClientId == user.ClientId.Value);
        }

        // Project only the fields needed by the details page.
        // Never expose encrypted access tokens to the view.
        var account = await accountQuery
            .Select(x => new SocialMediaAccountListItemViewModel
            {
                Id = x.Id,
                Platform = x.Platform,
                AccountType = x.AccountType,
                AccountName = x.AccountName,
                ProfileUrl = x.ProfileUrl,
                IsActive = x.IsActive,
                ConnectedAt = x.ConnectedAt
            })
            .FirstOrDefaultAsync();

        if (account == null)
            return NotFound();

        ViewData["Title"] = account.AccountName;
        ViewData["ModuleName"] = "Social Media Intelligence";

        return View(account);
    }


    /// <summary>
    /// Extracts publicly visible information from a registered YouTube page.
    ///
    /// SECURITY:
    /// - Only authorized users can access accounts belonging to their tenant.
    /// - Only YouTube URLs are accepted.
    /// - The operation uses POST with anti-forgery validation.
    /// - Extraction results are displayed but not persisted yet.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "PlatformAdmin,ClientAdmin,ClientViewer")]
    public async Task<IActionResult> ExtractYouTubeInfo(
        int id,
        CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
            return Challenge();

        // Retrieve the requested account while enforcing tenant isolation.
        var accountQuery = _context.SocialMediaAccounts
            .AsNoTracking()
            .Where(x => x.Id == id);

        if (!User.IsInRole("PlatformAdmin"))
        {
            if (user.ClientId == null)
                return Forbid();

            accountQuery = accountQuery
                .Where(x => x.ClientId == user.ClientId.Value);
        }

        var account = await accountQuery
            .Select(x => new SocialMediaAccountListItemViewModel
            {
                Id = x.Id,
                Platform = x.Platform,
                AccountType = x.AccountType,
                AccountName = x.AccountName,
                ProfileUrl = x.ProfileUrl,
                IsActive = x.IsActive,
                ConnectedAt = x.ConnectedAt
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (account == null)
            return NotFound();

        ViewData["Title"] = account.AccountName;
        ViewData["ModuleName"] = "Social Media Intelligence";

        // This collector is currently implemented only for YouTube.
        if (!string.Equals(account.Platform, "YouTube",
                StringComparison.OrdinalIgnoreCase))
        {
            ViewBag.CollectionError =
                "Extraction is currently supported only for YouTube accounts.";

            return View("Details", account);
        }

        // Restrict browser navigation to known YouTube domains.
        // This prevents a registered URL from being used to navigate
        // to arbitrary internal services or unrelated websites.
        if (!Uri.TryCreate(account.ProfileUrl, UriKind.Absolute, out var profileUri) ||
            (profileUri.Scheme != Uri.UriSchemeHttp &&
             profileUri.Scheme != Uri.UriSchemeHttps))
        {
            ViewBag.CollectionError = "The registered profile URL is invalid.";
            return View("Details", account);
        }

        var host = profileUri.Host;

        bool isYouTubeUrl =
            host.Equals("youtube.com", StringComparison.OrdinalIgnoreCase) ||
            host.EndsWith(".youtube.com", StringComparison.OrdinalIgnoreCase) ||
            host.Equals("youtu.be", StringComparison.OrdinalIgnoreCase);

        if (!isYouTubeUrl)
        {
            ViewBag.CollectionError =
                "The registered URL does not belong to YouTube.";

            return View("Details", account);
        }

        try
        {
            // Use the configured local Chrome CDP endpoint.
            var cdpEndpoint = _configuration["YouTube:CdpEndpoint"]
                              ?? "http://127.0.0.1:9222";

            var result = await _youTubeBrowserProvider.InspectPageAsync(
                cdpEndpoint,
                account.ProfileUrl,
                cancellationToken);

            // Keep the result in memory for display.
            // Database persistence will be implemented separately.
            ViewBag.ExtractionResult = result;
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            ViewBag.CollectionError =
                $"YouTube extraction failed: {ex.Message}";
        }

        return View("Details", account);
    }
}
