
using Microsoft.EntityFrameworkCore;
using SocialWebIntelligence.Core.DTOs;
using SocialWebIntelligence.Core.Entities;
using SocialWebIntelligence.Infrastructure.Data;

namespace SocialWebIntelligence.Infrastructure.Collectors.CompetitorPrice;

/// <summary>
/// Saves successfully extracted competitor product information
/// and appends price observations without destroying price history.
/// </summary>
public sealed class CompetitorPricePersistenceService
{
    private readonly SocialWebIntelligenceDbContext _context;

    public CompetitorPricePersistenceService(
        SocialWebIntelligenceDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Saves a successful extraction for a website owned by the
    /// specified client. Returns the product ID after saving.
    /// </summary>
    public async Task<int> SaveSuccessfulExtractionAsync(
        int clientId,
        int competitorWebsiteId,
        string productUrl,
        ProductExtractionResult extraction,
        CancellationToken cancellationToken = default)
    {
        // Do not persist failed or incomplete extractions.
        if (!extraction.IsSuccessful ||
            string.IsNullOrWhiteSpace(extraction.ProductName) ||
            !extraction.SellingPrice.HasValue ||
            extraction.SellingPrice.Value <= 0)
        {
            throw new InvalidOperationException(
                "Only successful extractions with a positive selling price can be saved.");
        }

        // Currency is required by the database entity.
        // Do not guess a currency when the website does not provide one.
        string currency = extraction.Currency?.Trim().ToUpperInvariant()
            ?? string.Empty;

        if (currency.Length != 3 ||
            !currency.All(char.IsAsciiLetter))
        {
            throw new InvalidOperationException(
                "A valid three-letter currency code is required.");
        }

        if (!Uri.TryCreate(productUrl, UriKind.Absolute, out var parsedUrl) ||
            (parsedUrl.Scheme != Uri.UriSchemeHttp &&
             parsedUrl.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException(
                "A valid HTTP or HTTPS product URL is required.",
                nameof(productUrl));
        }

        string normalizedProductUrl = parsedUrl
            .GetComponents(UriComponents.HttpRequestUrl, UriFormat.UriEscaped)
            .TrimEnd('/');

        // Verify tenant ownership through the website's parent competitor.
        // This prevents one client from saving data against another client's website.
        var website = await _context.CompetitorWebsites
            .FirstOrDefaultAsync(
                x => x.Id == competitorWebsiteId &&
                     x.Competitor != null &&
                     x.Competitor.ClientId == clientId,
                cancellationToken);

        if (website == null)
        {
            throw new UnauthorizedAccessException(
                "The competitor website does not belong to the specified client.");
        }

        // Find an existing product by its website and canonical product URL.
        var product = await _context.CompetitorProducts
            .FirstOrDefaultAsync(
                x => x.CompetitorWebsiteId == competitorWebsiteId &&
                     x.ProductUrl == normalizedProductUrl,
                cancellationToken);

        bool isNewProduct = product == null;
        DateTime collectedAt = DateTime.UtcNow;

        if (isNewProduct)
        {
            product = new CompetitorProduct
            {
                CompetitorWebsiteId = competitorWebsiteId,
                ProductUrl = normalizedProductUrl,
                ProductName = extraction.ProductName.Trim(),
               
                SKU = string.IsNullOrWhiteSpace(extraction.SKU)
                ? null
                : extraction.SKU.Trim(),

                Brand = string.IsNullOrWhiteSpace(extraction.Brand)
                ? null
                : extraction.Brand.Trim(),

                Model = string.IsNullOrWhiteSpace(extraction.Model)
                ? null
                : extraction.Model.Trim(),

                CreatedAt = collectedAt
            };

            _context.CompetitorProducts.Add(product);
        }
        else
        {
            // Refresh product identity only when the extractor provides
            // a non-empty value. Missing fields must not erase known data.
            bool productChanged = false;

            if (!string.IsNullOrWhiteSpace(extraction.ProductName) &&
                product!.ProductName != extraction.ProductName.Trim())
            {
                product.ProductName = extraction.ProductName.Trim();
                productChanged = true;
            }

            if (!string.IsNullOrWhiteSpace(extraction.SKU) &&
                product!.SKU != extraction.SKU.Trim())
            {
                product.SKU = extraction.SKU.Trim();
                productChanged = true;
            }

            if (!string.IsNullOrWhiteSpace(extraction.Brand) &&
                product!.Brand != extraction.Brand.Trim())
            {
                product.Brand = extraction.Brand.Trim();
                productChanged = true;
            }

            if (!string.IsNullOrWhiteSpace(extraction.Model) &&
                product!.Model != extraction.Model.Trim())
            {
                product.Model = extraction.Model.Trim();
                productChanged = true;
            }

            if (productChanged)
                product!.LastUpdatedAt = collectedAt;
        }

        // Always append a new observation.
        // Never update or delete an older price observation.
        //var observation = new CompetitorPriceObservation
        //{
        //    CompetitorProduct = product,
        //    RegularPrice = extraction.RegularPrice is > 0
        //        ? extraction.RegularPrice
        //        : null,
        //    SellingPrice = extraction.SellingPrice.Value,
        //    Currency = currency,
        //    Availability = string.IsNullOrWhiteSpace(extraction.Availability)
        //        ? "Unknown"
        //        : extraction.Availability.Trim(),
        //    ExtractionMethod = string.IsNullOrWhiteSpace(extraction.ExtractionMethod)
        //        ? "Unknown"
        //        : extraction.ExtractionMethod.Trim(),
        //    CollectedAt = collectedAt,


        //};


        // Retrieve the most recent observation for this product.
        // A newly registered product has no database ID or price history yet.
        CompetitorPriceObservation? previousObservation = null;

        if (product!.Id > 0)
        {
            previousObservation = await _context.CompetitorPriceObservations
                .AsNoTracking()
                .Where(x => x.CompetitorProductId == product.Id)
                .OrderByDescending(x => x.CollectedAt)
                .ThenByDescending(x => x.Id)
                .FirstOrDefaultAsync(cancellationToken);
        }

        decimal currentPrice = extraction.SellingPrice.Value;

        decimal? previousPrice = null;
        decimal? priceChangeAmount = null;
        decimal? priceChangePercentage = null;

        // The first observation establishes the baseline price.
        string priceChangeType = "Initial";

        if (previousObservation != null)
        {
            // Currency changes must not be treated as price increases or decreases.
            if (!string.Equals(
                    previousObservation.Currency,
                    currency,
                    StringComparison.OrdinalIgnoreCase))
            {
                priceChangeType = "CurrencyChanged";
            }
            else if (previousObservation.SellingPrice is > 0)
            {
                previousPrice = previousObservation.SellingPrice.Value;

                // Positive difference means an increase; negative means a decrease.
                decimal difference = currentPrice - previousPrice.Value;

                priceChangeAmount = difference;

                priceChangeType = difference switch
                {
                    > 0 => "Increased",
                    < 0 => "Decreased",
                    _ => "Unchanged"
                };

                // Calculate percentage relative to the previous selling price.
                priceChangePercentage = decimal.Round(
                    (difference / previousPrice.Value) * 100m,
                    4,
                    MidpointRounding.AwayFromZero);
            }
        }

        // Always append a new observation.
        // Never update or delete an older price observation.
        var observation = new CompetitorPriceObservation
        {
            CompetitorProduct = product,
            RegularPrice = extraction.RegularPrice is > 0
                ? extraction.RegularPrice
                : null,
            SellingPrice = currentPrice,
            PreviousSellingPrice = previousPrice,
            PriceChangeAmount = priceChangeAmount,
            PriceChangePercentage = priceChangePercentage,
            PriceChangeType = priceChangeType,
            Currency = currency,
            Availability = string.IsNullOrWhiteSpace(extraction.Availability)
                ? "Unknown"
                : extraction.Availability.Trim(),
            ExtractionMethod = string.IsNullOrWhiteSpace(extraction.ExtractionMethod)
                ? "Unknown"
                : extraction.ExtractionMethod.Trim(),
            CollectedAt = collectedAt
        };

        _context.CompetitorPriceObservations.Add(observation);


        _context.CompetitorPriceObservations.Add(observation);

        // Update the website's successful collection timestamp.
        website.LastCollectedAt = collectedAt;

        await _context.SaveChangesAsync(cancellationToken);

        return product!.Id;
    }
}
