
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SocialWebIntelligence.Core.DTOs;
using SocialWebIntelligence.Core.Entities;
using SocialWebIntelligence.Infrastructure.Collectors.SocialMedia.YouTube;
using SocialWebIntelligence.Infrastructure.Data;
using SocialWebIntelligence.Infrastructure.Identity;
using SocialWebIntelligence.Infrastructure.Services.SocialMedia.YouTube;
using SocialWebIntelligence.Web.ViewModels.SocialMedia;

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
    private readonly YouTubeChannelExtractionService _youTubeChannelExtractionService;
    private readonly YouTubeChannelPersistenceService _youTubeChannelPersistenceService;
    // Discovers publicly visible videos and Shorts from a YouTube channel.
    private readonly YouTubeVideoDiscoveryService _youTubeVideoDiscoveryService;

    // Inserts new video records and updates previously collected records.
    private readonly YouTubeVideoPersistenceService _youTubeVideoPersistenceService;
    private readonly ILogger<SocialMediaController> _logger;

    //public SocialMediaController(
    //    SocialWebIntelligenceDbContext context,
    //    UserManager<ApplicationUser> userManager)
    //{
    //    _context = context;
    //    _userManager = userManager;
    //}

    /// <summary>
    /// Receives the browser, extraction and persistence services required
    /// for collecting YouTube channel information.
    ///
    /// The controller coordinates the workflow; each service retains
    /// responsibility for its own operation.
    /// </summary>
    public SocialMediaController(
        SocialWebIntelligenceDbContext context,
        UserManager<ApplicationUser> userManager,
        YouTubeCdpBrowserProvider youTubeBrowserProvider,
        YouTubeChannelExtractionService youTubeChannelExtractionService,
        YouTubeChannelPersistenceService youTubeChannelPersistenceService,
        IConfiguration configuration,
        YouTubeVideoDiscoveryService youTubeVideoDiscoveryService,
        YouTubeVideoPersistenceService youTubeVideoPersistenceService,
        ILogger<SocialMediaController> logger)
    {
        _context = context;
        _userManager = userManager;
        _youTubeBrowserProvider = youTubeBrowserProvider;
        _youTubeChannelExtractionService = youTubeChannelExtractionService;
        _youTubeChannelPersistenceService = youTubeChannelPersistenceService;
        _configuration = configuration;
        _youTubeVideoDiscoveryService = youTubeVideoDiscoveryService;
        _youTubeVideoPersistenceService = youTubeVideoPersistenceService;
        _logger = logger;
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

        // Load the persisted YouTube profile separately from the account.
        // This allows collected information to remain visible on normal page visits.
        // Load the saved YouTube channel profile for this account.
        if (account.Platform == "YouTube")
        {
            var channelProfile = await _context.YouTubeChannelProfiles
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.SocialMediaAccountId == account.Id);

            ViewBag.PersistedChannelProfile = channelProfile;

            // Videos are loaded through the profile ID belonging to this
            // already-authorized social media account.
            if (channelProfile != null)
            {
                ViewBag.PersistedVideos = await _context.YouTubeVideos
                    .AsNoTracking()
                    .Where(x => x.YouTubeChannelProfileId == channelProfile.Id)
                    .OrderByDescending(x => x.PublishedAt.HasValue)
                    .ThenByDescending(x => x.PublishedAt)
                    .Take(50)
                    .ToListAsync();
            }
        }


        // Load recent collection attempts for this authorized social media account.
        // The account ID filter prevents history from other accounts being exposed.
        ViewBag.CollectionAttempts = await _context.SocialMediaCollectionAttempts
            .AsNoTracking()
            .Where(x => x.SocialMediaAccountId == id)
            .OrderByDescending(x => x.StartedAt)
            .Take(20)
            .ToListAsync();


        ViewData["Title"] = account.AccountName;
        ViewData["ModuleName"] = "Social Media Intelligence";

        return View(account);
    }


    /// <summary>
    /// Collects and persists publicly visible YouTube channel information.
    ///
    /// WORKFLOW:
    /// 1. Validate the registered account and its tenant ownership.
    /// 2. Capture the YouTube page through the local CDP browser.
    /// 3. Extract structured channel information from the captured HTML.
    /// 4. Insert or update the channel profile in MariaDB.
    ///
    /// SECURITY:
    /// - Only authorized users can access this action.
    /// - Client users are restricted to their own ClientId.
    /// - Only YouTube URLs are accepted.
    /// - The operation uses POST with anti-forgery validation.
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

        // Keep this query tracked because the persistence service updates
        // the registered account's PlatformAccountId, AccountName and LastSyncedAt.
        var accountQuery = _context.SocialMediaAccounts
            .Where(x => x.Id == id);

        // Enforce tenant isolation before retrieving the account.
        // PlatformAdmin intentionally retains cross-client access.
        if (!User.IsInRole("PlatformAdmin"))
        {
            if (user.ClientId == null)
                return Forbid();

            accountQuery = accountQuery
                .Where(x => x.ClientId == user.ClientId.Value);
        }

        var account = await accountQuery
            .FirstOrDefaultAsync(cancellationToken);

        if (account == null)
            return NotFound();

        // Prepare the existing Details view model.
        // The entity itself is never passed to the view, so sensitive
        // fields such as encrypted access tokens are not exposed.
        var accountViewModel = new SocialMediaAccountListItemViewModel
        {
            Id = account.Id,
            Platform = account.Platform,
            AccountType = account.AccountType,
            AccountName = account.AccountName,
            ProfileUrl = account.ProfileUrl,
            IsActive = account.IsActive,
            ConnectedAt = account.ConnectedAt
        };

        ViewData["Title"] = account.AccountName;
        ViewData["ModuleName"] = "Social Media Intelligence";

        // This collector is currently implemented only for YouTube.
        if (!string.Equals(
                account.Platform,
                "YouTube",
                StringComparison.OrdinalIgnoreCase))
        {
            ViewBag.CollectionError =
                "Extraction is currently supported only for YouTube accounts.";

            return View("Details", accountViewModel);
        }

        // Validate the registered URL before browser navigation.
        // This prevents the registered URL from being used to navigate
        // to unrelated domains or arbitrary internal services.
        if (!Uri.TryCreate(
                account.ProfileUrl,
                UriKind.Absolute,
                out var profileUri) ||
            (profileUri.Scheme != Uri.UriSchemeHttp &&
             profileUri.Scheme != Uri.UriSchemeHttps))
        {
            ViewBag.CollectionError =
                "The registered profile URL is invalid.";

            return View("Details", accountViewModel);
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

            return View("Details", accountViewModel);
        }
        // Create a collection-history record before starting browser automation.
        // Saving it separately ensures that even an unsuccessful collection
        // can be recorded in the database.
        var collectionAttempt = new SocialMediaCollectionAttempt
        {
            SocialMediaAccountId = account.Id,
            StartedAt = DateTime.UtcNow,
            Status = "Running"
        };

        _context.SocialMediaCollectionAttempts.Add(collectionAttempt);

        await _context.SaveChangesAsync(cancellationToken);

        // Tracks whether the channel profile was successfully persisted.
        // This determines whether a later failure should be Partial or Failed.
        bool channelProfileSaved = false;

        try
        {
            // STEP 1: Capture the YouTube page using the existing CDP browser.
            var cdpEndpoint = _configuration["YouTube:CdpEndpoint"]
                              ?? "http://127.0.0.1:9222";

            var browserResult = await _youTubeBrowserProvider.InspectPageAsync(
                cdpEndpoint,
                account.ProfileUrl,
                cancellationToken);

            // STEP 2: Convert the captured HTML into structured channel data.
            // The extraction service is independent of browser automation,
            // so the same parser can later be reused with another HTML source.
            var channelProfileDto =
                _youTubeChannelExtractionService.Extract(browserResult.Html);

            // STEP 3: Insert a new profile or update the existing profile.
            // The persistence service also synchronizes the registered
            // account's platform ID, account name and last-sync timestamp.
            var savedProfile = await _youTubeChannelPersistenceService.SaveAsync(
                account,
                channelProfileDto,
                cancellationToken);

            // The channel profile is now safely persisted.
            // If subsequent video collection fails, the attempt will be Partial.
            channelProfileSaved = true;

            // STEP 4: Discover the latest publicly visible videos and Shorts.
            // The channel profile must be saved first because each video record
            // references its database ID.
            var discoveredVideos = await _youTubeVideoDiscoveryService
                .DiscoverLatestVideosAsync(
                    cdpEndpoint,
                    account.ProfileUrl,
                    maxVideosPerType: 25,
                    cancellationToken: cancellationToken);

            // STEP 5: Insert new videos and update previously collected records.
            // Persist discovered videos and receive separate insert/update counts.
            var videoPersistenceResult = await _youTubeVideoPersistenceService.SaveAsync(
                savedProfile,
                discoveredVideos,
                cancellationToken);

            // Update collection statistics after video persistence succeeds.
            collectionAttempt.RecordsDiscovered = discoveredVideos.Count;
            collectionAttempt.RecordsInserted = videoPersistenceResult.Inserted;
            collectionAttempt.RecordsUpdated = videoPersistenceResult.Updated;

            collectionAttempt.Status = "Succeeded";
            collectionAttempt.CompletedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync(cancellationToken); ;


            // STEP 6: Supply the results to the Details view.
            // The profile entity is supplied separately from the account
            // view model so the view can display the newly collected data.
            accountViewModel.AccountName = account.AccountName;

            ViewData["Title"] = account.AccountName;
            ViewBag.ExtractionResult = browserResult;
            ViewBag.PersistedChannelProfile = savedProfile;
            // Make collection results available to the Details view.
            ViewBag.DiscoveredVideoCount = discoveredVideos.Count;
            ViewBag.SavedVideoCount = (videoPersistenceResult.Inserted + videoPersistenceResult.Updated);

            //TempData["SuccessMessage"] =
            //    "YouTube channel information extracted and saved successfully.";

            TempData["SuccessMessage"] =
               $"{videoPersistenceResult.Inserted} new videos inserted and " +
                $"{videoPersistenceResult.Updated} existing videos updated.";
        }
        catch (OperationCanceledException)
        when (cancellationToken.IsCancellationRequested)
        {
            // A cancelled operation may already have saved its channel profile.
            // Preserve that information in the collection history.
            collectionAttempt.Status = channelProfileSaved
                ? "Partial"
                : "Failed";

            collectionAttempt.CompletedAt = DateTime.UtcNow;
            collectionAttempt.FailureReason = "Collection was cancelled.";

            // The original HTTP request token is cancelled, so use an independent
            // token for the best-effort attempt-status update.
            try
            {
                await _context.SaveChangesAsync(CancellationToken.None);
            }
            catch (Exception saveException)
            {
                _logger.LogError(
                    saveException,
                    "Could not update cancelled collection attempt {AttemptId}.",
                    collectionAttempt.Id);
            }

            throw;
        }
        catch (Exception ex)
        {
            // A saved channel profile means the collection partially succeeded,
            // even if subsequent video discovery or persistence failed.
            collectionAttempt.Status = channelProfileSaved
                ? "Partial"
                : "Failed";

            collectionAttempt.CompletedAt = DateTime.UtcNow;

            // Keep the full error internally for diagnostics, with a bounded
            // database value so exceptionally long messages cannot exceed the column.
            collectionAttempt.FailureReason = ex.Message.Length > 2000
                ? ex.Message[..2000]
                : ex.Message;

            try
            {
                await _context.SaveChangesAsync(CancellationToken.None);
            }
            catch (Exception saveException)
            {
                _logger.LogError(
                    saveException,
                    "Could not update failed collection attempt {AttemptId}.",
                    collectionAttempt.Id);
            }

            _logger.LogError(
                ex,
                "YouTube extraction or persistence failed for social media account {AccountId}.",
                id);

            ViewBag.CollectionError =
                "YouTube extraction or saving failed. Check the application logs for details.";
        }

        return View("Details", accountViewModel);
    }
}
