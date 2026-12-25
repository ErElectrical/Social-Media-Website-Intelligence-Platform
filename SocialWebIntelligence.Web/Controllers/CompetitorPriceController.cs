
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SocialWebIntelligence.Core.Entities;
using SocialWebIntelligence.Infrastructure.Collectors.CompetitorPrice;
using SocialWebIntelligence.Infrastructure.Collectors.Websites;
using SocialWebIntelligence.Infrastructure.Data;
using SocialWebIntelligence.Infrastructure.Identity;
using SocialWebIntelligence.Web.ViewModels.CompetitorPrice;
using System.Collections.Generic;
using System.Threading.Channels;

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
    // Extracts product information from the supplied product page.
    private readonly HtmlProductExtractor _productExtractor;

    // Saves product details and appends price observations.
    private readonly CompetitorPricePersistenceService _pricePersistenceService;

    // Records every competitor website collection attempt independently.
    private readonly WebsiteCollectionAttemptService _collectionAttemptService;

    public CompetitorPriceController(
       SocialWebIntelligenceDbContext context,
       UserManager<ApplicationUser> userManager,
       HtmlProductExtractor productExtractor,
       CompetitorPricePersistenceService pricePersistenceService,
       WebsiteCollectionAttemptService collectionAttemptService)
    {
        _context = context;
        _userManager = userManager;
        _productExtractor = productExtractor;
        _pricePersistenceService = pricePersistenceService;
        _collectionAttemptService = collectionAttemptService;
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


    /// <summary>
    /// Displays products registered under a competitor website.
    /// Users can only access websites belonging to their own client.
    /// </summary>
    [Authorize(Roles = "PlatformAdmin,ClientAdmin,ClientViewer")]
    [HttpGet]
    public async Task<IActionResult> Products(int websiteId)
    {
        var website = await GetAccessibleCompetitorWebsiteAsync(websiteId);

        if (website == null)
            return NotFound();

        // Load products and their price observations.
        // The latest observation is used only for display;
        // older observations remain stored in the database.
        //var products = await _context.CompetitorProducts
        //    .AsNoTracking()
        //    .Where(x => x.CompetitorWebsiteId == websiteId)
        //    .Include(x => x.PriceObservations)
        //    .OrderBy(x => x.ProductName)
        //    .ToListAsync();

        //var model = new CompetitorProductListViewModel
        //{
        //    WebsiteId = website.Id,
        //    WebsiteName = website.WebsiteName,
        //    CompetitorName = website.Competitor!.CompanyName,
        //    CompetitorId = website.CompetitorId,

        //    Products = products.Select(product =>
        //    {
        //        var latestObservation = product.PriceObservations
        //            .OrderByDescending(x => x.CollectedAt)
        //            .FirstOrDefault();

        //        return new CompetitorProductItemViewModel
        //        {
        //            Id = product.Id,

        //            ProductName = product.ProductName,
        //            SKU = product.SKU,
        //            Brand = product.Brand,
        //            Model = product.Model,
        //            ProductUrl = product.ProductUrl,
        //            LatestSellingPrice = latestObservation?.SellingPrice,
        //            Currency = latestObservation?.Currency,
        //            Availability = latestObservation?.Availability,
        //            LastCollectedAt = latestObservation?.CollectedAt
        //        };
        //    }).ToList()
        //};

        // Load products with only their latest price observation.
        // Historical observations remain in the database and are loaded
        // separately when the user opens a product's price history.
        var products = await _context.CompetitorProducts
            .AsNoTracking()
            .Where(x => x.CompetitorWebsiteId == websiteId)
            .OrderBy(x => x.ProductName)
            .Select(product => new
            {
                Product = product,

                // Select only the latest observation for this product.
                // Id provides a deterministic tie-breaker when collection
                // timestamps are identical.
                LatestObservation = product.PriceObservations
                    .OrderByDescending(o => o.CollectedAt)
                    .ThenByDescending(o => o.Id)
                    .Select(o => new
                    {
                        o.SellingPrice,
                        o.PreviousSellingPrice,
                        o.PriceChangeAmount,
                        o.PriceChangePercentage,
                        o.PriceChangeType,
                        o.Currency,
                        o.Availability,
                        o.CollectedAt
                    })
                    .FirstOrDefault()
            })
            .ToListAsync();

        // Build the listing ViewModel from the selected product information
        // and its latest price observation.
        var model = new CompetitorProductListViewModel
        {
            WebsiteId = website.Id,
            WebsiteName = website.WebsiteName,
            CompetitorName = website.Competitor!.CompanyName,
            CompetitorId = website.CompetitorId,

            Products = products.Select(item => new CompetitorProductItemViewModel
            {
                Id = item.Product.Id,
                ProductName = item.Product.ProductName,
                SKU = item.Product.SKU,
                Brand = item.Product.Brand,
                Model = item.Product.Model,
                ProductUrl = item.Product.ProductUrl,

                LatestSellingPrice = item.LatestObservation?.SellingPrice,
                PreviousSellingPrice = item.LatestObservation?.PreviousSellingPrice,
                PriceChangeAmount = item.LatestObservation?.PriceChangeAmount,
                PriceChangePercentage = item.LatestObservation?.PriceChangePercentage,
                PriceChangeType = item.LatestObservation?.PriceChangeType,

                Currency = item.LatestObservation?.Currency,
                Availability = item.LatestObservation?.Availability,
                LastCollectedAt = item.LatestObservation?.CollectedAt
            }).ToList()
        };
        ViewData["ModuleName"] = "Competitor Price Intelligence";

        return View(model);
    }

    /// <summary>
    /// Displays the form for manually registering a product.
    /// Only administrators can add products.
    /// </summary>
    /// 


    /// <summary>
    /// Displays the complete historical price observations for one product.
    /// Access is restricted to the current user's client.
    /// </summary>
    [Authorize(Roles = "PlatformAdmin,ClientAdmin,ClientViewer")]
    [HttpGet]
    public async Task<IActionResult> ProductHistory(int productId)
    {
        // Find the product and its associated website.
        var product = await _context.CompetitorProducts
            .AsNoTracking()
            .Include(x => x.CompetitorWebsite)
            .FirstOrDefaultAsync(x => x.Id == productId);

        if (product == null)
            return NotFound();

        // Reuse the existing tenant access check.
        // This prevents users from viewing another client's product history.
        var website = await GetAccessibleCompetitorWebsiteAsync(
            product.CompetitorWebsiteId);

        if (website == null)
            return NotFound();

        // Retrieve every recorded price observation, newest first.
        // Id provides a deterministic order when timestamps are identical.
        var observations = await _context.CompetitorPriceObservations
            .AsNoTracking()
            .Where(x => x.CompetitorProductId == productId)
            .OrderByDescending(x => x.CollectedAt)
            .ThenByDescending(x => x.Id)
            .ToListAsync();

        // Build the page model using the existing persisted observations.
        var model = new CompetitorProductHistoryViewModel
        {
            ProductId = product.Id,
            WebsiteId = website.Id,
            CompetitorId = website.CompetitorId,

            ProductName = product.ProductName,
            SKU = product.SKU,
            Brand = product.Brand,
            Model = product.Model,
            ProductUrl = product.ProductUrl,

            WebsiteName = website.WebsiteName,
            CompetitorName = website.Competitor!.CompanyName,

            LatestSellingPrice = observations.FirstOrDefault()?.SellingPrice,
            Currency = observations.FirstOrDefault()?.Currency,

            History = observations.Select(observation =>
                new CompetitorPriceHistoryItemViewModel
                {
                    Id = observation.Id,
                    RegularPrice = observation.RegularPrice,
                    SellingPrice = observation.SellingPrice,
                    PreviousSellingPrice = observation.PreviousSellingPrice,
                    PriceChangeAmount = observation.PriceChangeAmount,
                    PriceChangePercentage = observation.PriceChangePercentage,
                    PriceChangeType = observation.PriceChangeType,
                    Currency = observation.Currency,
                    Availability = observation.Availability,
                    ExtractionMethod = observation.ExtractionMethod,
                    CollectedAt = observation.CollectedAt
                }).ToList()
        };

        ViewData["ModuleName"] = "Competitor Price Intelligence";

        return View("ProductHistory", model);
    }

    [Authorize(Roles = "PlatformAdmin,ClientAdmin")]
    [HttpGet]
    public async Task<IActionResult> AddProduct(int websiteId)
    {
        var website = await GetAccessibleCompetitorWebsiteAsync(websiteId);

        if (website == null)
            return NotFound();

        ViewData["ModuleName"] = "Competitor Price Intelligence";
        ViewBag.WebsiteName = website.WebsiteName;

        return View(new CompetitorProductCreateViewModel
        {
            WebsiteId = website.Id
        });
    }

    /// <summary>
    /// Saves a manually registered product under its competitor website.
    /// Ownership is verified through the parent competitor.
    /// </summary>

    /// <summary>
    /// Registers a competitor product using submitted HTML form values.
    /// </summary>
    [Authorize(Roles = "PlatformAdmin,ClientAdmin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddProduct()
    {
        ViewData["ModuleName"] = "Competitor Price Intelligence";

        // Read the submitted form fields directly.
        var form = await Request.ReadFormAsync();

        // Extract and validate the website ID.
        if (!int.TryParse(form["WebsiteId"], out int websiteId))
            return BadRequest("Invalid website ID.");

        // Extract product information.
        string productName = form["ProductName"].ToString().Trim();
        string productUrl = form["ProductUrl"].ToString().Trim();

        string? brand = form["Brand"].ToString().Trim();
        string? sku = form["SKU"].ToString().Trim();
        string? model = form["Model"].ToString().Trim();

        // Verify that the website belongs to the current user's tenant.
        var website = await GetAccessibleCompetitorWebsiteAsync(websiteId);

        if (website == null)
            return NotFound("Competitor website not found.");

        // Validate required fields.
        if (string.IsNullOrWhiteSpace(productName))
            return BadRequest("Product name is required.");

        if (!Uri.TryCreate(productUrl, UriKind.Absolute, out var parsedUri) ||
            (parsedUri.Scheme != Uri.UriSchemeHttp &&
             parsedUri.Scheme != Uri.UriSchemeHttps))
        {
            return BadRequest("Enter a valid HTTP or HTTPS product URL.");
        }

        // Avoid duplicate products under the same competitor website.
        bool alreadyExists = await _context.CompetitorProducts
            .AnyAsync(x =>
                x.CompetitorWebsiteId == website.Id &&
                x.ProductUrl == productUrl);

        if (alreadyExists)
            return BadRequest("This product URL is already registered.");

        // Create the product record.
        var product = new CompetitorProduct
        {
            CompetitorWebsiteId = website.Id,
            ProductName = productName,
            ProductUrl = productUrl,
            Brand = string.IsNullOrWhiteSpace(brand) ? null : brand,
            SKU = string.IsNullOrWhiteSpace(sku) ? null : sku,
            Model = string.IsNullOrWhiteSpace(model) ? null : model,
            CreatedAt = DateTime.UtcNow
        };

        _context.CompetitorProducts.Add(product);

        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Product registered successfully.";

        return RedirectToAction(
            nameof(Products),
            new { websiteId = website.Id });
    }


    /// <summary>
    /// Retrieves a competitor website only when the current user
    /// can access its parent competitor.
    /// PlatformAdmin can access all tenants.
    /// Other users are restricted to their own ClientId.
    /// </summary>
    private async Task<CompetitorWebsite?>
        GetAccessibleCompetitorWebsiteAsync(int websiteId)
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
            return null;

        var query = _context.CompetitorWebsites
            .Include(x => x.Competitor)
            .AsQueryable();

        if (!User.IsInRole("PlatformAdmin"))
        {
            if (user.ClientId == null)
                return null;

            int clientId = user.ClientId.Value;

            query = query.Where(x =>
                x.Competitor != null &&
                x.Competitor.ClientId == clientId);
        }

        return await query.FirstOrDefaultAsync(x => x.Id == websiteId);
    }

    /// <summary>
    /// Displays the product extraction form.
    /// The website dropdown contains only websites accessible to the current user.
    /// </summary>
    [Authorize(Roles = "PlatformAdmin,ClientAdmin")]
    [HttpGet]
    public async Task<IActionResult> ExtractProduct(int? websiteId)
    {
        var model = new CompetitorProductExtractionViewModel
        {
            CompetitorWebsiteId = websiteId ?? 0
        };

        await LoadAccessibleExtractionWebsitesAsync(model);

        ViewData["ModuleName"] = "Competitor Price Intelligence";

        return View(model);
    }

    /// <summary>
    /// Extracts product information and saves a new price observation
    /// when the extraction contains all mandatory information.
    /// </summary>
    [Authorize(Roles = "PlatformAdmin,ClientAdmin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExtractProduct(
        CompetitorProductExtractionViewModel model,
        CancellationToken cancellationToken)
    {
        ViewData["ModuleName"] = "Competitor Price Intelligence";

        if (!ModelState.IsValid)
        {
            await LoadAccessibleExtractionWebsitesAsync(model);
            return View(model);
        }

        // Resolve the selected website through the existing tenant-access check.
        // Never trust a website ID merely because it came from the submitted form.
        var website = await GetAccessibleCompetitorWebsiteAsync(
            model.CompetitorWebsiteId);

        if (website == null)
            return NotFound();

        if (!website.IsActive)
        {
            ModelState.AddModelError(
                nameof(model.CompetitorWebsiteId),
                "This competitor website is currently inactive.");

            await LoadAccessibleExtractionWebsitesAsync(model);
            return View(model);
        }

        string productUrl = model.ProductUrl.Trim();

        // Only allow product pages belonging to the selected registered website.
        // This prevents the extraction endpoint from being used to fetch unrelated hosts.
        if (!IsProductUrlUnderWebsite(productUrl, website.Url))
        {
            ModelState.AddModelError(
                nameof(model.ProductUrl),
                "The product URL must belong to the selected competitor website.");

            await LoadAccessibleExtractionWebsitesAsync(model);
            return View(model);
        }

        // Extract the product information from the submitted product page.
        var extraction = await _productExtractor.ExtractAsync(
            productUrl,
            cancellationToken);

        // Record the website collection attempt before deciding whether
        // product information is sufficient for price persistence.
        // Use the authorized CompetitorWebsite.Id, never a MonitoredSource ID.
        await _collectionAttemptService.RecordAttemptAsync(
            competitorWebsiteId: website.Id,
            collectionMethod: "HttpClient",
            statusCode: extraction.HttpStatusCode,
            finalUrl: extraction.FinalUrl,
            accessibilityStatus: extraction.AccessibilityStatus,
            failureReason: extraction.FailureReason,
            responseTimeMs: extraction.ResponseTimeMs,
            cancellationToken: cancellationToken);



        model.ExtractionCompleted = true;
        model.ProductName = extraction.ProductName;
        model.SKU = extraction.SKU;
        model.Brand = extraction.Brand;
        model.Model = extraction.Model;
        model.RegularPrice = extraction.RegularPrice;
        model.SellingPrice = extraction.SellingPrice;
        model.Currency = extraction.Currency;
        model.Availability = extraction.Availability;
        model.ExtractionMethod = extraction.ExtractionMethod;

        // The persistence service requires a currency code.
        // Do not save a price observation if the extractor could not identify it.
        if (!extraction.IsSuccessful ||
            string.IsNullOrWhiteSpace(extraction.Currency))
        {
            model.FailureReason = !string.IsNullOrWhiteSpace(extraction.FailureReason)
                ? extraction.FailureReason
                : "The product price was found, but its currency could not be identified.";

            await LoadAccessibleExtractionWebsitesAsync(model);
            return View(model);
        }

        var user = await _userManager.GetUserAsync(User);

        if (user == null)
            return Challenge();

        // PlatformAdmin can work across tenants. For persistence, use the actual
        // owner ClientId of the already-authorized website.
        // ClientAdmin must use their own authenticated ClientId.
        int ownerClientId;

        if (User.IsInRole("PlatformAdmin"))
        {
            ownerClientId = website.Competitor!.ClientId;
        }
        else
        {
            if (user.ClientId == null)
                return Forbid();

            ownerClientId = user.ClientId.Value;
        }

        // Create or update the product and append a new historical price observation.
        int savedProductId = await _pricePersistenceService.SaveSuccessfulExtractionAsync(
            ownerClientId,
            website.Id,
            productUrl,
            extraction,
            cancellationToken);

        TempData["SuccessMessage"] =
            $"Product extracted successfully. Product ID: {savedProductId}. A new price observation has been saved.";

        return RedirectToAction(
            nameof(Products),
            new { websiteId = website.Id });
    }

    /// <summary>
    /// Loads active competitor websites available to the current user.
    /// PlatformAdmin sees all tenants; other users see only their own tenant.
    /// </summary>
    private async Task LoadAccessibleExtractionWebsitesAsync(
        CompetitorProductExtractionViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
            return;

        var query = _context.CompetitorWebsites
            .AsNoTracking()
            .Include(x => x.Competitor)
            .Where(x => x.IsActive && x.Competitor != null);

        if (!User.IsInRole("PlatformAdmin"))
        {
            if (user.ClientId == null)
                return;

            int clientId = user.ClientId.Value;

            query = query.Where(x => x.Competitor!.ClientId == clientId);
        }

        var websites = await query
            .OrderBy(x => x.Competitor!.CompanyName)
            .ThenBy(x => x.WebsiteName)
            .ToListAsync();

        model.CompetitorWebsites = websites
            .Select(x => new SelectListItem
            {
                Value = x.Id.ToString(),
                Text = $"{x.Competitor!.CompanyName} - {x.WebsiteName}",
                Selected = x.Id == model.CompetitorWebsiteId
            })
            .ToList();
    }

    /// <summary>
    /// Checks that a product URL belongs to the selected registered website.
    /// Allows the registered hostname, its subdomains, and the www variation.
    /// 
    /// A security detail: The URL check is intentional. 
    /// Without it, a user could select a registered competitor and submit an unrelated internal or external URL for the server to fetch.
    /// Restricting the host to the selected website reduces that server-side request risk.
    /// </summary>
    private static bool IsProductUrlUnderWebsite(
        string productUrl,
        string registeredWebsiteUrl)
    {
        if (!Uri.TryCreate(productUrl, UriKind.Absolute, out var productUri) ||
            !Uri.TryCreate(registeredWebsiteUrl, UriKind.Absolute, out var websiteUri))
        {
            return false;
        }

        if ((productUri.Scheme != Uri.UriSchemeHttp &&
             productUri.Scheme != Uri.UriSchemeHttps) ||
            (websiteUri.Scheme != Uri.UriSchemeHttp &&
             websiteUri.Scheme != Uri.UriSchemeHttps))
        {
            return false;
        }

        // Treat www.example.com and example.com as the same base hostname.
        string productHost = productUri.Host.TrimEnd('.');
        string websiteHost = websiteUri.Host.TrimEnd('.');

        if (productHost.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
            productHost = productHost[4..];

        if (websiteHost.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
            websiteHost = websiteHost[4..];

        return productHost.Equals(
                   websiteHost,
                   StringComparison.OrdinalIgnoreCase)
               || productHost.EndsWith(
                   "." + websiteHost,
                   StringComparison.OrdinalIgnoreCase);
    }



    /// <summary>
    /// Displays the Competitor Price Intelligence dashboard.
    /// All dashboard data is restricted to the current tenant,
    /// except for PlatformAdmin users who can view all clients.
    /// The dashboard will use:
    //- Last 30 days for price-change KPIs.
    //- Last 14 days for the daily price-movement chart.
    //- Latest 10 records for recent price changes and collection failures.
    //- Tenant filtering through Competitor.ClientId, with the existing PlatformAdmin access pattern preserved.
//    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Dashboard()
    {
        ViewData["ModuleName"] = "Competitor Price Intelligence";

        // Identify the currently authenticated user.
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
        {
            return Challenge();
        }

        // Start with all competitors. Non-platform administrators
        // are restricted to competitors owned by their ClientId.
        var competitorsQuery = _context.Competitors
            .AsNoTracking()
            .AsQueryable();

        if (!User.IsInRole("PlatformAdmin"))
        {
            competitorsQuery = competitorsQuery
                .Where(c => c.ClientId == user.ClientId);
        }

        // All website-related queries use this tenant-scoped query
        // so that website and collection data cannot cross tenants.
        var websiteIdsQuery = _context.CompetitorWebsites
            .AsNoTracking()
            .Where(w => competitorsQuery.Any(c => c.Id == w.CompetitorId))
            .Select(w => w.Id);

        var productsQuery = _context.CompetitorProducts
            .AsNoTracking()
            .Where(p => websiteIdsQuery.Contains(p.CompetitorWebsiteId));

        var observationsQuery = _context.CompetitorPriceObservations
            .AsNoTracking()
            .Where(o => productsQuery.Any(p => p.Id == o.CompetitorProductId));

        var collectionAttemptsQuery = _context.WebsiteCollectionAttempts
            .AsNoTracking()
            .Where(a => websiteIdsQuery.Contains(a.CompetitorWebsiteId));

        // The dashboard uses UTC boundaries because collection timestamps
        // are stored in UTC throughout the application.
        var now = DateTime.UtcNow;
        var thirtyDaysAgo = now.AddDays(-30);
        var fourteenDaysAgo = now.Date.AddDays(-13);

        var model = new CompetitorPriceDashboardViewModel();

        // ---------------------------------------------------------
        // 1. Competitor, website and product statistics
        // ---------------------------------------------------------

        model.TotalCompetitors = await competitorsQuery.CountAsync();

        model.ActiveCompetitors = await competitorsQuery
            .CountAsync(c => c.IsActive);

        model.TotalWebsites = await websiteIdsQuery.CountAsync();

        model.ActiveWebsites = await _context.CompetitorWebsites
            .AsNoTracking()
            .Where(w => websiteIdsQuery.Contains(w.Id) && w.IsActive)
            .CountAsync();

        model.TotalProducts = await productsQuery.CountAsync();

        // ---------------------------------------------------------
        // 2. Price movement statistics for the last 30 days
        // ---------------------------------------------------------

        var recentObservationsQuery = observationsQuery
            .Where(o => o.CollectedAt >= thirtyDaysAgo);

        model.PriceIncreases = await recentObservationsQuery
            .CountAsync(o => o.PriceChangeType == "Increased");

        model.PriceDecreases = await recentObservationsQuery
            .CountAsync(o => o.PriceChangeType == "Decreased");

        // Currency changes are kept separate from actual price increases
        // and decreases because the two currencies cannot be compared.
        model.TotalPriceChanges =
            model.PriceIncreases + model.PriceDecreases;

        // ---------------------------------------------------------
        // 3. Daily price movements for the last 14 days
        // ---------------------------------------------------------

        var dailyMovementData = await observationsQuery
            .Where(o =>
                o.CollectedAt >= fourteenDaysAgo &&
                o.CollectedAt <= now &&
                (o.PriceChangeType == "Increased" ||
                 o.PriceChangeType == "Decreased" ||
                 o.PriceChangeType == "Unchanged"))
            .GroupBy(o => o.CollectedAt.Date)
            .Select(g => new
            {
                Date = g.Key,

                Increases = g.Count(o =>
                    o.PriceChangeType == "Increased"),

                Decreases = g.Count(o =>
                    o.PriceChangeType == "Decreased"),

                Unchanged = g.Count(o =>
                    o.PriceChangeType == "Unchanged")
            })
            .ToListAsync();

        // Include dates with zero activity so the chart has a continuous
        // 14-day timeline instead of displaying only active dates.
        var dailyMovementLookup = dailyMovementData
            .ToDictionary(x => x.Date.Date);

        for (var i = 0; i < 14; i++)
        {
            var date = fourteenDaysAgo.AddDays(i);

            if (dailyMovementLookup.TryGetValue(date.Date, out var movement))
            {
                model.DailyPriceMovements.Add(
                    new DailyPriceMovementViewModel
                    {
                        Date = date,
                        Increases = movement.Increases,
                        Decreases = movement.Decreases,
                        Unchanged = movement.Unchanged
                    });
            }
            else
            {
                model.DailyPriceMovements.Add(
                    new DailyPriceMovementViewModel
                    {
                        Date = date,
                        Increases = 0,
                        Decreases = 0,
                        Unchanged = 0
                    });
            }
        }

        // ---------------------------------------------------------
        // 4. Latest price changes
        // ---------------------------------------------------------

        model.RecentPriceChanges = await observationsQuery
            .Where(o =>
                o.PriceChangeType == "Increased" ||
                o.PriceChangeType == "Decreased" ||
                o.PriceChangeType == "CurrencyChanged")
            .OrderByDescending(o => o.CollectedAt)
            .ThenByDescending(o => o.Id)
            .Take(10)
            .Select(o => new RecentPriceChangeViewModel
            {
                ProductId = o.CompetitorProductId,

                ProductName = o.CompetitorProduct!.ProductName,

                CompetitorName = o.CompetitorProduct!
                    .CompetitorWebsite!.Competitor!.CompanyName,

                PreviousSellingPrice = o.PreviousSellingPrice,
                SellingPrice = o.SellingPrice,

                PriceChangeAmount = o.PriceChangeAmount,
                PriceChangePercentage = o.PriceChangePercentage,

                Currency = o.Currency,
                PriceChangeType = o.PriceChangeType,

                CollectedAt = o.CollectedAt
            })
            .ToListAsync();

        // ---------------------------------------------------------
        // 5. Competitor comparison
        // ---------------------------------------------------------

        model.CompetitorSummaries = await competitorsQuery
            .OrderBy(c => c.CompanyName)
            .Select(c => new CompetitorDashboardSummaryViewModel
            {
                CompetitorId = c.Id,
                CompetitorName = c.CompanyName,

                WebsiteCount = _context.CompetitorWebsites
                    .Count(w => w.CompetitorId == c.Id),

                ProductCount = _context.CompetitorProducts
                    .Count(p =>
                        p.CompetitorWebsite != null &&
                        p.CompetitorWebsite.CompetitorId == c.Id),

                PriceIncreases = _context.CompetitorPriceObservations
                    .Count(o =>
                        o.CompetitorProduct != null &&
                        o.CompetitorProduct.CompetitorWebsite != null &&
                        o.CompetitorProduct.CompetitorWebsite.CompetitorId == c.Id &&
                        o.CollectedAt >= thirtyDaysAgo &&
                        o.PriceChangeType == "Increased"),

                PriceDecreases = _context.CompetitorPriceObservations
                    .Count(o =>
                        o.CompetitorProduct != null &&
                        o.CompetitorProduct.CompetitorWebsite != null &&
                        o.CompetitorProduct.CompetitorWebsite.CompetitorId == c.Id &&
                        o.CollectedAt >= thirtyDaysAgo &&
                        o.PriceChangeType == "Decreased")
            })
            .ToListAsync();

        // ---------------------------------------------------------
        // 6. Website collection health
        // ---------------------------------------------------------

        model.TotalCollectionAttempts =
            await collectionAttemptsQuery.CountAsync();

        // AccessibilityStatus is the result classification recorded
        // by the collection service. "Accessible" is the success value.
        model.SuccessfulCollectionAttempts =
            await collectionAttemptsQuery.CountAsync(
                a => a.AccessibilityStatus == "Accessible");

        model.FailedCollectionAttempts =
            model.TotalCollectionAttempts -
            model.SuccessfulCollectionAttempts;

        // Avoid division by zero when no collection has been attempted.
        if (model.TotalCollectionAttempts > 0)
        {
            model.CollectionSuccessRate = Math.Round(
                (decimal)model.SuccessfulCollectionAttempts /
                model.TotalCollectionAttempts * 100,
                2);
        }

        // ---------------------------------------------------------
        // 7. Latest collection failures
        // ---------------------------------------------------------

        model.RecentCollectionFailures = await collectionAttemptsQuery
            .Where(a => a.AccessibilityStatus != "Accessible")
            .OrderByDescending(a => a.CollectedAt)
            .ThenByDescending(a => a.Id)
            .Take(10)
            .Select(a => new RecentCollectionFailureViewModel
            {
                CompetitorName = a.CompetitorWebsite!
                    .Competitor!.CompanyName,

                WebsiteName = a.CompetitorWebsite!.WebsiteName,

                AccessibilityStatus = a.AccessibilityStatus,

                StatusCode = a.StatusCode,
                FailureReason = a.FailureReason,

                CollectedAt = a.CollectedAt
            })
            .ToListAsync();

        return View(model);
    }


}
