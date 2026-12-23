
using Microsoft.EntityFrameworkCore;
using SocialWebIntelligence.Core.DTOs;
using SocialWebIntelligence.Core.Entities;
using SocialWebIntelligence.Infrastructure.Collectors.CompetitorPrice;
using SocialWebIntelligence.Infrastructure.Data;

namespace SocialWebIntelligence.Tests;

/// <summary>
/// Tests product persistence, historical price tracking,
/// and tenant isolation without requiring a live MariaDB server.
/// </summary>
public class CompetitorPricePersistenceServiceTests
{
    private static async Task<SocialWebIntelligenceDbContext> CreateContextAsync(
        int clientId = 1)
    {
        // Give each test its own isolated in-memory database.
        var options = new DbContextOptionsBuilder<SocialWebIntelligenceDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        var context = new SocialWebIntelligenceDbContext(options);

        // Create the client and its competitor website ownership chain.
        var client = new Client
        {
            Id = clientId,
            CompanyName = "Test Client"
        };

        var competitor = new Competitor
        {
            Id = 1,
            ClientId = clientId,
            CompanyName = "Test Competitor"
        };

        var website = new CompetitorWebsite
        {
            Id = 1,
            CompetitorId = competitor.Id,
            WebsiteName = "Test Store",
            Url = "https://example.com",
            Competitor = competitor
        };

        context.Clients.Add(client);
        context.Competitors.Add(competitor);
        context.CompetitorWebsites.Add(website);

        await context.SaveChangesAsync();

        return context;
    }

    /// <summary>
    /// Creates a valid product extraction result for testing.
    /// </summary>
    private static ProductExtractionResult CreateExtraction(decimal price)
    {
        return new ProductExtractionResult
        {
            IsSuccessful = true,
            ProductName = "Vivo T5X 5G",
            SKU = "322101",
            Brand = "Vivo",
            SellingPrice = price,
            Currency = "INR",
            Availability = "InStock",
            ExtractionMethod = "HTML"
        };
    }

    [Fact]
    public async Task SaveSuccessfulExtraction_CreatesProductAndPriceObservation()
    {
        await using var context = await CreateContextAsync();

        var service = new CompetitorPricePersistenceService(context);

        int productId = await service.SaveSuccessfulExtractionAsync(
            1,
            1,
            "https://example.com/vivo-t5x",
            CreateExtraction(30999m));

        var product = await context.CompetitorProducts
            .Include(x => x.PriceObservations)
            .SingleAsync();

        Assert.Equal(product.Id, productId);
        Assert.Equal("Vivo T5X 5G", product.ProductName);
        Assert.Equal("322101", product.SKU);
        Assert.Single(product.PriceObservations);
        Assert.Equal(30999m, product.PriceObservations.First().SellingPrice);
        Assert.Equal("INR", product.PriceObservations.First().Currency);
    }

    [Fact]
    public async Task SaveSuccessfulExtraction_ReusesProductAndPreservesPriceHistory()
    {
        await using var context = await CreateContextAsync();

        var service = new CompetitorPricePersistenceService(context);

        // First collection records the original selling price.
        int firstProductId = await service.SaveSuccessfulExtractionAsync(
            1,
            1,
            "https://example.com/vivo-t5x",
            CreateExtraction(30999m));

        // Second collection records a changed price for the same product.
        int secondProductId = await service.SaveSuccessfulExtractionAsync(
            1,
            1,
            "https://example.com/vivo-t5x",
            CreateExtraction(29999m));

        var products = await context.CompetitorProducts
            .Include(x => x.PriceObservations)
            .ToListAsync();

        Assert.Equal(firstProductId, secondProductId);
        Assert.Single(products);

        // Both prices must remain available as historical observations.
        Assert.Equal(2, products[0].PriceObservations.Count);

        Assert.Contains(
            products[0].PriceObservations,
            x => x.SellingPrice == 30999m);

        Assert.Contains(
            products[0].PriceObservations,
            x => x.SellingPrice == 29999m);
    }

    [Fact]
    public async Task SaveSuccessfulExtraction_RejectsAnotherClientsWebsite()
    {
        await using var context = await CreateContextAsync(clientId: 2);

        var service = new CompetitorPricePersistenceService(context);

        // Client 1 must not be allowed to save against Client 2's website.
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.SaveSuccessfulExtractionAsync(
                1,
                1,
                "https://example.com/vivo-t5x",
                CreateExtraction(30999m)));

        Assert.Empty(await context.CompetitorProducts.ToListAsync());
        Assert.Empty(await context.CompetitorPriceObservations.ToListAsync());
    }
}
