using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SocialWebIntelligence.Core.DTOs;
using SocialWebIntelligence.Core.Entities;
using SocialWebIntelligence.Infrastructure.Collectors.Websites;
using SocialWebIntelligence.Infrastructure.Collectors.WebSites;
using SocialWebIntelligence.Infrastructure.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

namespace SocialWebIntelligence.Web.Controllers
{
    [Authorize]
    public class SourcesController : Controller
    {

        private readonly SocialWebIntelligenceDbContext _context;
        private readonly WebsiteContactCollectionService _collectionService;
        private readonly WebsiteCollectionPersistenceService _persistenceService;
        // Saves About page snapshots and tracks changes between collections.
        private readonly AboutPagePersistenceService _aboutPagePersistenceService;
        private readonly AboutPageCollectionService _aboutPageCollectionService;
        // Discovers Contact, About and other relevant pages on a website.
        private readonly WebsitePageDiscoveryService _pageDiscoveryService;

        private readonly GeneralPageCollectionService _generalPageCollectionService;

        // Collects structured information from individual news articles.
        private readonly NewsPageCollectionService _newsPageCollectionService;

        // Saves news article snapshots and detects content changes.
        private readonly NewsPagePersistenceService _newsPagePersistenceService;

        // Discovers individual article URLs from News listing pages.
        private readonly NewsArticleDiscoveryService _newsArticleDiscoveryService;

        private readonly ILogger<SourcesController> _logger;

        // Discovers article URLs from News listing pages.


        //
        private readonly GeneralPagePersistenceService _generalPagePersistenceService;



        private int? CurrentClientId =>
                int.TryParse(
                    User.FindFirstValue("ClientId"),
                    out var clientId)
                    ? clientId
                    : null;

        private bool IsPlatformAdmin =>
            User.IsInRole("PlatformAdmin");
        public SourcesController(
            SocialWebIntelligenceDbContext context,
            WebsiteContactCollectionService collectionService,
            WebsiteCollectionPersistenceService persistenceService,
            AboutPagePersistenceService aboutPagePersistenceService,
            AboutPageCollectionService aboutPageCollectionService,
            WebsitePageDiscoveryService pageDiscoveryService,
            GeneralPageCollectionService generalPageCollectionService,
            NewsPageCollectionService newsPageCollectionService,
            NewsPagePersistenceService newsPagePersistenceService,
            NewsArticleDiscoveryService newsArticleDiscoveryService,
            ILogger<SourcesController> logger,
            GeneralPagePersistenceService generalPagePersistenceService

            )
        {
            _context = context;
            _collectionService = collectionService;
            _persistenceService = persistenceService;
            _aboutPagePersistenceService = aboutPagePersistenceService;
            _aboutPageCollectionService = aboutPageCollectionService;
            _pageDiscoveryService = pageDiscoveryService;
            _generalPageCollectionService = generalPageCollectionService;
            _newsArticleDiscoveryService = newsArticleDiscoveryService;
            _newsPageCollectionService = newsPageCollectionService;
            _newsPagePersistenceService = newsPagePersistenceService;
            _logger = logger;
            _generalPagePersistenceService = generalPagePersistenceService;
        }
        public async Task<IActionResult> Index()
        {
            var query = _context.MonitoredSources.AsQueryable();

            if (!IsPlatformAdmin)
            {
                if (!CurrentClientId.HasValue)
                    return Forbid();

                query = query.Where(x => x.ClientId == CurrentClientId.Value);
            }

            var sources = await query
                .OrderByDescending(x => x.CreatedAt)
                .ToListAsync();

            return View(sources);

        }

        [HttpGet]
        [Authorize(Roles = "PlatformAdmin")]
        public async Task<IActionResult> Create()
        {
            ViewBag.Clients = await _context.Clients
                .Where(x => x.IsActive)
                .OrderBy(x => x.CompanyName)
                .ToListAsync();

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "PlatformAdmin")]
        public async Task<IActionResult> Create(SocialWebIntelligence.Core.Entities.MonitoredSource source, int clientId)
        {
            if (!Uri.TryCreate(source.Url, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp &&
                uri.Scheme != Uri.UriSchemeHttps))
            {
                ModelState.AddModelError(
                    nameof(source.Url),
                    "Enter a valid HTTP or HTTPS URL.");
            }

            if (!Enum.IsDefined(typeof(
                SocialWebIntelligence.Core.Entities.SourcePlatform),
                source.Platform))
            {
                ModelState.AddModelError(
                    nameof(source.Platform),
                    "Select a valid platform.");
            }
            var client = await _context.Clients
                        .FirstOrDefaultAsync(x => x.Id == clientId && x.IsActive);

            if (client == null)
            {
                ModelState.AddModelError(
                    "ClientId",
                    "Please select a valid active client.");
            }
            else
            {
                source.ClientId = client.Id;
            }

            if (!ModelState.IsValid)
            {
                ViewBag.Clients = await _context.Clients
                    .Where(x => x.IsActive)
                    .OrderBy(x => x.CompanyName)
                    .ToListAsync();

                return View(source);
            }

            source.CreatedAt = DateTime.UtcNow;
            source.IsActive = true;
            _context.MonitoredSources.Add(source);

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));


        }


        [HttpGet]

        public async Task<IActionResult> Edit(int id)
        {
            //var source = await _context.MonitoredSources.FindAsync(id);
            //if(source == null)
            //{
            //    return NotFound();
            //}
            //return View(source);

            var query = _context.MonitoredSources.AsQueryable();
            if (!IsPlatformAdmin)
            {
                if (!CurrentClientId.HasValue)
                {
                    return Forbid();
                }

                query = query.Where(x => x.ClientId == CurrentClientId);
            }

            var source = await query.FirstOrDefaultAsync(x => x.Id == id);
            if (source == null) {

                return NotFound();

            }

            return View(source);
        }

        [HttpPost]
        [AutoValidateAntiforgeryToken]

        public async Task<IActionResult> Edit( int id , [Bind("Id,CompanyName,Platform,Url")]  SocialWebIntelligence.Core.Entities.MonitoredSource source)
        {
            if(id != source.Id)
            {
                return NotFound();
            }
            if (!Uri.TryCreate(source.Url, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp &&
                 uri.Scheme != Uri.UriSchemeHttps))
            {
                ModelState.AddModelError(nameof(source.Url),
                    "Enter a valid HTTP or HTTPS URL.");
            }

            if (!ModelState.IsValid)
                return View(source);

            var query = _context.MonitoredSources.AsQueryable();

            if (!IsPlatformAdmin)
            {
                if (!CurrentClientId.HasValue)
                    return Forbid();

                query = query.Where(x => x.ClientId == CurrentClientId.Value);
            }

            var existing = await query.FirstOrDefaultAsync(x => x.Id == id);

            if (existing == null)
                return NotFound();

            existing.CompanyName = source.CompanyName;
            existing.Platform = source.Platform;
            existing.Url = source.Url;

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var query = _context.MonitoredSources.AsQueryable();

            if (!IsPlatformAdmin)
            {
                if (!CurrentClientId.HasValue)
                    return Forbid();

                query = query.Where(x => x.ClientId == CurrentClientId.Value);
            }

            var source = await query.FirstOrDefaultAsync(x => x.Id == id);

            if (source == null)
                return NotFound();

            _context.MonitoredSources.Remove(source);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleStatus(int id)
        {
            var query = _context.MonitoredSources.AsQueryable();

            if (!IsPlatformAdmin)
            {
                if (!CurrentClientId.HasValue)
                    return Forbid();

                query = query.Where(x => x.ClientId == CurrentClientId.Value);
            }

            var source = await query.FirstOrDefaultAsync(x => x.Id == id);

            if (source == null)
                return NotFound();

            source.IsActive = !source.IsActive;

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]


        public async Task<IActionResult> Collect(
            int id,
            CancellationToken cancellationToken)
        {
            // =========================================================
            // STEP 1: RETRIEVE AND VALIDATE THE MONITORED SOURCE
            // =========================================================

            // Start with all monitored sources.
            var query = _context.MonitoredSources.AsQueryable();

            // Platform administrators can access all sources.
            // Other users are restricted to their own client's sources.
            if (!IsPlatformAdmin)
            {
                if (!CurrentClientId.HasValue)
                    return Forbid();

                query = query.Where(x =>
                    x.ClientId == CurrentClientId.Value);
            }

            // Retrieve the requested source within the authorized scope.
            var source = await query.FirstOrDefaultAsync(
                x => x.Id == id,
                cancellationToken);

            if (source == null)
                return NotFound();

            // Only active sources can be collected.
            if (!source.IsActive)
            {
                TempData["Error"] = "This source is disabled.";
                return RedirectToAction(nameof(Index));
            }

            // This action currently supports website sources only.
            if (source.Platform != SourcePlatform.Website)
            {
                TempData["Error"] =
                    "Only website sources are supported currently.";

                return RedirectToAction(nameof(Index));
            }


            // =========================================================
            // STEP 2: INITIALIZE COLLECTION STATUS
            // =========================================================

            // These flags help distinguish a completed collection from
            // a collection where individual modules encountered errors.
            bool collectionCompleted = true;

            // The primary Contact collection result is kept separately
            // because it determines the main success message.
            WebsiteCollectionSaveResult contactSaveResult = null;


            try
            {
                // =====================================================
                // WORKFLOW 1: CONTACT INFORMATION INTELLIGENCE
                // =====================================================

                try
                {
                    // Collect contact information from the website.
                    var contactResult = await _collectionService.CollectAsync(
                        source.Url,
                        cancellationToken);

                    if (contactResult == null)
                    {
                        // A missing Contact Us page is not a fatal error.
                        // Other intelligence workflows must still execute.
                        TempData["ContactStatus"] =
                            "No Contact Us page discovered. Skipped.";
                    }
                    else
                    {
                        // Persist contact information and detect changes.
                        contactSaveResult = await _persistenceService.SaveAsync(
                            source.Id,
                            contactResult,
                            cancellationToken);

                        TempData["ContactStatus"] =
                            contactSaveResult.Status.ToString();
                    }
                }
                catch (OperationCanceledException)
                    when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    // Contact collection failure must not stop other modules.
                    collectionCompleted = false;

                    TempData["ContactStatus"] = "Collection failed.";

                    _logger.LogError(
                        ex,
                        "Contact information collection failed for source {SourceId}",
                        source.Id);
                }


                // =====================================================
                // WORKFLOW 2: DISCOVER WEBSITE PAGES
                // =====================================================

                // Discover the website's pages once.
                // The result will be reused by About, News, Products,
                // and Services collection workflows.
                var discoveredPages =
                    await _pageDiscoveryService.DiscoverPagesAsync(
                        source.Url,
                        cancellationToken);


                // =====================================================
                // WORKFLOW 3: ABOUT PAGE INTELLIGENCE
                // =====================================================

                try
                {
                    // First, check whether an About page has previously
                    // been collected successfully.
                    var aboutPage = await _context.WebsiteCollections
                        .Where(x =>
                            x.MonitoredSourceId == source.Id &&
                            x.PageType == "About" &&
                            x.IsSuccessful)
                        .Select(x => x.PageUrl)
                        .FirstOrDefaultAsync(cancellationToken);

                    // If no previous About page exists, use the current
                    // website discovery result to locate one.
                    if (string.IsNullOrWhiteSpace(aboutPage))
                    {
                        aboutPage = discoveredPages
                            .FirstOrDefault(x =>
                                string.Equals(
                                    x.PageType,
                                    "About",
                                    StringComparison.OrdinalIgnoreCase))
                            ?.PageUrl;
                    }

                    if (!string.IsNullOrWhiteSpace(aboutPage))
                    {
                        // Extract About page information.
                        var aboutResult =
                            await _aboutPageCollectionService.CollectAsync(
                                aboutPage,
                                cancellationToken);

                        // Persist the About snapshot and detect changes.
                        var aboutSaveResult =
                            await _aboutPagePersistenceService.SaveAsync(
                                source.Id,
                                aboutResult,
                                cancellationToken);

                        TempData["AboutStatus"] =
                            aboutSaveResult.Status.ToString();
                    }
                    else
                    {
                        TempData["AboutStatus"] =
                            "No About page discovered. Skipped.";
                    }
                }
                catch (OperationCanceledException)
                    when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    collectionCompleted = false;

                    TempData["AboutStatus"] = "Collection failed.";

                    _logger.LogError(
                        ex,
                        "About page collection failed for source {SourceId}",
                        source.Id);
                }


                // =====================================================
                // WORKFLOW 4: NEWS INTELLIGENCE
                // =====================================================

                // Select all discovered News listing pages.
                var newsListingPages = discoveredPages
                    .Where(x =>
                        string.Equals(
                            x.PageType,
                            "News",
                            StringComparison.OrdinalIgnoreCase))
                    .Select(x => x.PageUrl)
                    .Where(url => !string.IsNullOrWhiteSpace(url))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                // Prevent the same article from being processed more
                // than once during this collection run.
                var discoveredArticleUrls = new HashSet<string>(
                    StringComparer.OrdinalIgnoreCase);

                // Track News collection outcomes.
                int newArticles = 0;
                int changedArticles = 0;
                int unchangedArticles = 0;
                int failedArticles = 0;

                foreach (var listingUrl in newsListingPages)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    try
                    {
                        // Discover individual article URLs from this
                        // News listing page.
                        var articleUrls =
                            await _newsArticleDiscoveryService.DiscoverAsync(
                                listingUrl,
                                cancellationToken);

                        foreach (var articleUrl in articleUrls)
                        {
                            cancellationToken.ThrowIfCancellationRequested();

                            // Ignore empty URLs and duplicate articles.
                            if (string.IsNullOrWhiteSpace(articleUrl) ||
                                !discoveredArticleUrls.Add(articleUrl))
                            {
                                continue;
                            }

                            try
                            {
                                // Extract information from the article.
                                var newsResult =
                                    await _newsPageCollectionService.CollectAsync(
                                        articleUrl,
                                        cancellationToken);

                                // Persist the article snapshot and detect changes.
                                var newsSaveResult =
                                    await _newsPagePersistenceService.SaveAsync(
                                        source.Id,
                                        newsResult,
                                        cancellationToken);

                                // Update the appropriate collection counter.
                                switch (newsSaveResult.Status)
                                {
                                    case WebsiteCollectionSaveStatus.New:
                                        newArticles++;
                                        break;

                                    case WebsiteCollectionSaveStatus.Changed:
                                        changedArticles++;
                                        break;

                                    case WebsiteCollectionSaveStatus.Unchanged:
                                        unchangedArticles++;
                                        break;
                                }
                            }
                            catch (OperationCanceledException)
                                when (cancellationToken.IsCancellationRequested)
                            {
                                throw;
                            }
                            catch (Exception ex)
                            {
                                failedArticles++;

                                _logger.LogError(
                                    ex,
                                    "News article collection failed for {ArticleUrl}",
                                    articleUrl);
                            }
                        }
                    }
                    catch (OperationCanceledException)
                        when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        // A failed listing page should not prevent other
                        // News listing pages from being processed.
                        failedArticles++;

                        _logger.LogError(
                            ex,
                            "News listing discovery failed for {ListingUrl}",
                            listingUrl);
                    }
                }

                // Display News collection statistics on the Sources page.
                TempData["NewsStatus"] =
                    $"News: {newArticles} new, " +
                    $"{changedArticles} changed, " +
                    $"{unchangedArticles} unchanged, " +
                    $"{failedArticles} failed.";

                if (failedArticles > 0)
                    collectionCompleted = false;


                // =====================================================
                // WORKFLOW 5: PRODUCTS AND SERVICES INTELLIGENCE
                // =====================================================

                // Select Products and Services pages from the existing
                // discovery result.
                var generalPages = discoveredPages
                    .Where(x =>
                        (string.Equals(
                            x.PageType,
                            "Products",
                            StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(
                            x.PageType,
                            "Services",
                            StringComparison.OrdinalIgnoreCase)) &&
                        !string.IsNullOrWhiteSpace(x.PageUrl))
                    .GroupBy(x => new
                    {
                        PageType = x.PageType.Trim().ToLowerInvariant(),
                        PageUrl = x.PageUrl.Trim().ToLowerInvariant()
                    })
                    .Select(g => g.First())
                    .ToList();

                // Track Products and Services collection outcomes.
                int newGeneralPages = 0;
                int changedGeneralPages = 0;
                int unchangedGeneralPages = 0;
                int failedGeneralPages = 0;

                foreach (var page in generalPages)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    try
                    {
                        // Extract Products or Services information.
                        var generalResult =
                            await _generalPageCollectionService.CollectAsync(
                                page.PageUrl,
                                cancellationToken);

                        // Persist the snapshot and detect content changes.
                        var saveResult =
                            await _generalPagePersistenceService.SaveAsync(
                                source.Id,
                                generalResult,
                                page.PageType,
                                cancellationToken);

                        // Update the appropriate collection counter.
                        switch (saveResult.Status)
                        {
                            case WebsiteCollectionSaveStatus.New:
                                newGeneralPages++;
                                break;

                            case WebsiteCollectionSaveStatus.Changed:
                                changedGeneralPages++;
                                break;

                            case WebsiteCollectionSaveStatus.Unchanged:
                                unchangedGeneralPages++;
                                break;
                        }
                    }
                    catch (OperationCanceledException)
                        when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        failedGeneralPages++;

                        _logger.LogError(
                            ex,
                            "{PageType} collection failed for {PageUrl}",
                            page.PageType,
                            page.PageUrl);
                    }
                }

                // Display Products and Services collection statistics.
                TempData["GeneralPageStatus"] =
                    $"Products/Services: {newGeneralPages} new, " +
                    $"{changedGeneralPages} changed, " +
                    $"{unchangedGeneralPages} unchanged, " +
                    $"{failedGeneralPages} failed.";

                if (failedGeneralPages > 0)
                    collectionCompleted = false;


                // =====================================================
                // STEP 6: UPDATE SOURCE COLLECTION TIMESTAMP
                // =====================================================

                // This timestamp indicates that the collection process
                // reached the end. It does not guarantee that every page
                // was collected successfully.
                source.LastCollectedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync(cancellationToken);


                // =====================================================
                // STEP 7: DISPLAY OVERALL COLLECTION RESULT
                // =====================================================

                if (contactSaveResult != null)
                {
                    switch (contactSaveResult.Status)
                    {
                        case WebsiteCollectionSaveStatus.New:
                            TempData["Success"] =
                                $"First contact collection saved. " +
                                $"Record ID: {contactSaveResult.Collection.Id}";
                            break;

                        case WebsiteCollectionSaveStatus.Changed:
                            TempData["Success"] =
                                $"Contact information changed. " +
                                $"New snapshot ID: {contactSaveResult.Collection.Id}";
                            break;

                        case WebsiteCollectionSaveStatus.Unchanged:
                            TempData["Success"] =
                                "No contact information changes detected.";
                            break;
                    }
                }
                else
                {
                    TempData["Success"] =
                        "Website intelligence collection process completed.";
                }

                if (!collectionCompleted)
                {
                    TempData["Warning"] =
                        "Collection completed with some errors. " +
                        "Check individual module statuses.";
                }
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                // Preserve an actual request cancellation.
                throw;
            }
            catch (TaskCanceledException ex)
            {
                // A timeout can occur when an external website takes
                // too long to respond.
                _logger.LogWarning(
                    ex,
                    "Website collection timed out for source {SourceId}",
                    source.Id);

                TempData["Error"] =
                    "Website collection timed out. Please try again.";
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(
                    ex,
                    "HTTP request failed for source {SourceId}",
                    source.Id);

                TempData["Error"] =
                    "Website request failed. Please check the website availability.";
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Unexpected collection error for source {SourceId}",
                    source.Id);

                TempData["Error"] =
                    "An unexpected error occurred during website collection.";
            }

            return RedirectToAction(nameof(Index));
        }



        // Temporary endpoint for verifying About page persistence in MariaDB.
        // Keep this endpoint local during development; remove it before deployment.
        [HttpGet]
        public async Task<IActionResult> TestAboutPersistence(
            int monitoredSourceId,
            string pageUrl,
            CancellationToken cancellationToken)
        {
            try
            {
                // Step 1: Download the page and extract About information.
                var result = await _aboutPageCollectionService.CollectAsync(
                    pageUrl,
                    cancellationToken);

                // Step 2: Save the extracted information as a database snapshot.
                var saveResult = await _aboutPagePersistenceService.SaveAsync(
                    monitoredSourceId,
                    result,
                    cancellationToken);

                return Json(new
                {
                    saveResult.Status,
                    CollectionId = saveResult.Collection.Id,
                    saveResult.Collection.PageUrl,
                    saveResult.Collection.PageType,
                    saveResult.Changes
                });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (HttpRequestException ex)
            {
                return StatusCode(502, ex.Message);
            }
        }


        // Displays all saved About page snapshots for a monitored company.
        [HttpGet]
        public async Task<IActionResult> AboutHistory(int id)
        {
            // Find the company selected from the Sources dashboard.
            //var source = await _context.MonitoredSources
            //    .FirstOrDefaultAsync(x => x.Id == id);

            var query = _context.MonitoredSources.AsQueryable();

            if (!IsPlatformAdmin)
            {
                if (!CurrentClientId.HasValue)
                    return Forbid();

                query = query.Where(x => x.ClientId == CurrentClientId.Value);
            }

            var source = await query.FirstOrDefaultAsync(x => x.Id == id);

            if (source == null)
                return NotFound();

            // Retrieve only About snapshots belonging to this company.
            // Newest collections appear first.
            var collections = await _context.WebsiteCollections
                .Where(x =>
                    x.MonitoredSourceId == id &&
                    x.PageType == "About" &&
                    x.IsSuccessful)
                .OrderByDescending(x => x.CollectedAt)
                .ThenByDescending(x => x.Id)
                .ToListAsync();

            
            ViewBag.CompanyName = source.CompanyName;
            ViewBag.SourceId = source.Id;

            return View(collections);
        }


        // Displays pages discovered by the recursive website crawler.
        [HttpGet]
        public async Task<IActionResult> DiscoveredPages(
            int id,
            CancellationToken cancellationToken)
        {
            // Find the selected monitored company.
            //var source = await _context.MonitoredSources
            //    .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

            var query = _context.MonitoredSources.AsQueryable();

            if (!IsPlatformAdmin)
            {
                if (!CurrentClientId.HasValue)
                    return Forbid();

                query = query.Where(x => x.ClientId == CurrentClientId.Value);
            }

            var source = await query.FirstOrDefaultAsync(
                x => x.Id == id,
                cancellationToken);

            if (source == null)
                return NotFound();

            if (source.Platform != SourcePlatform.Website)
                return BadRequest("Page discovery is supported only for website sources.");

            ViewBag.CompanyName = source.CompanyName;
            ViewBag.SourceId = source.Id;
            ViewBag.WebsiteUrl = source.Url;

            try
            {
                // Run recursive discovery. Results are displayed, not saved.
                var discoveredPages = await _pageDiscoveryService.DiscoverPagesAsync(
                    source.Url,
                    cancellationToken);

                return View(discoveredPages);
            }
            catch (HttpRequestException ex)
            {
                ViewBag.Error = $"Website discovery failed: {ex.Message}";

                return View(new List<DiscoverWebsitePage>());
            }
        }


        // Returns one saved About snapshot for inline display on the history page.
        [HttpGet]
        public async Task<IActionResult> GetAboutDetails(int id)
        {
            // Retrieve the selected snapshot without downloading the website again.
            //var snapshot = await _context.WebsiteCollections
            //    .FirstOrDefaultAsync(x =>
            //        x.Id == id &&
            //        x.PageType == "About" &&
            //        x.IsSuccessful &&
            //        _context.MonitoredSources.Any(s => s.Id == x.MonitoredSourceId));

            var snapshot = await _context.WebsiteCollections
                .FirstOrDefaultAsync(x =>
                x.Id == id && x.PageType == "About" &&
                x.IsSuccessful &&
                _context.MonitoredSources.Any(s =>
                s.Id == x.MonitoredSourceId && (
                IsPlatformAdmin || CurrentClientId.HasValue &&
                s.ClientId == CurrentClientId)));

            if (snapshot == null)
                return NotFound(new { message = "About snapshot not found." });

            // Convert the stored JSON into the original structured About DTO.
            var aboutInformation =
                JsonSerializer.Deserialize<AboutInformation>(
                    snapshot.ExtractedDataJson,
                    new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });

            if (aboutInformation == null)
                return BadRequest(new { message = "Unable to read saved About information." });

            return Json(new
            {
                snapshot.Id,
                snapshot.PageUrl,
                snapshot.PageTitle,
                snapshot.HttpStatusCode,
                snapshot.CollectedAt,
                snapshot.ContentHash,
                AboutInformation = aboutInformation
            });
        }



        [HttpGet]
        public async Task<IActionResult> ChangeHistory()
        {

            if(!IsPlatformAdmin && !CurrentClientId.HasValue)
            {
                return Forbid();


            }


            // Join change records with their snapshots and registered companies.
            var changes = await (
                from change in _context.WebsiteCollectionChanges
                join collection in _context.WebsiteCollections
                    on change.WebsiteCollectionId equals collection.Id
                join source in _context.MonitoredSources
                    on collection.MonitoredSourceId equals source.Id

                where IsPlatformAdmin ||
                (CurrentClientId.HasValue &&
                source.ClientId == CurrentClientId.Value)

                orderby change.DetectedAt descending
                
                select new WebsiteChangeHistoryItem
                {
                    ChangeId = change.Id,
                    WebsiteCollectionId = collection.Id,
                    CompanyName = source.CompanyName,
                    PageType = collection.PageType,
                    PageUrl = collection.PageUrl,
                    Field = change.Field,
                    ChangeType = change.ChangeType,
                    OldValue = change.OldValue,
                    NewValue = change.NewValue,
                    DetectedAt = change.DetectedAt
                })
                .ToListAsync();

            return View(changes);
        }

        // Collects and displays structured information from a discovered
        // Products or Services page.
        [HttpGet]
        public async Task<IActionResult> GeneralPageDetails(
            int id,
            string pageUrl,
            CancellationToken cancellationToken)
        {
            //var source = await _context.MonitoredSources
            //    .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

            var query = _context.MonitoredSources.AsQueryable();

            if (!IsPlatformAdmin)
            {
                if (!CurrentClientId.HasValue)
                    return Forbid();

                query = query.Where(x => x.ClientId == CurrentClientId.Value);
            }

            var source = await query.FirstOrDefaultAsync(
                x => x.Id == id,
                cancellationToken);

            if (source == null)
                return NotFound();

            if (source.Platform != SourcePlatform.Website)
                return BadRequest("This operation is supported only for website sources.");

            if (string.IsNullOrWhiteSpace(pageUrl) ||
                !Uri.TryCreate(pageUrl, UriKind.Absolute, out var requestedUri) ||
                (requestedUri.Scheme != Uri.UriSchemeHttp &&
                 requestedUri.Scheme != Uri.UriSchemeHttps))
            {
                return BadRequest("A valid HTTP or HTTPS page URL is required.");
            }

            ViewBag.CompanyName = source.CompanyName;
            ViewBag.SourceId = source.Id;

            try
            {
                // Verify that the requested URL is actually one of the
                // Products or Services pages discovered for this website.
                var discoveredPages = await _pageDiscoveryService.DiscoverPagesAsync(
                    source.Url,
                    cancellationToken);

                var discoveredPage = discoveredPages.FirstOrDefault(page =>
                    (page.PageType == "Products" || page.PageType == "Services") &&
                    string.Equals(
                        page.PageUrl,
                        requestedUri.AbsoluteUri,
                        StringComparison.OrdinalIgnoreCase));

                if (discoveredPage == null)
                    return BadRequest("The requested page was not discovered for this website.");

                // Collect the discovered page and extract its structured information.
                var result = await _generalPageCollectionService.CollectAsync(
                    discoveredPage.PageUrl,
                    cancellationToken);

                ViewBag.PageType = discoveredPage.PageType;

                var viewName = discoveredPage.PageType == "Products"
                    ? "ProductDetails"
                    : "ServiceDetails";

                return View(viewName, result);
            }
            catch (HttpRequestException ex)
            {
                ViewBag.Error = $"Page collection failed: {ex.Message}";

                var viewName = requestedUri.AbsolutePath.Contains(
                    "product", StringComparison.OrdinalIgnoreCase)
                    ? "ProductDetails"
                    : "ServiceDetails";

                return View(viewName, null);
            }
        }



    }
}

