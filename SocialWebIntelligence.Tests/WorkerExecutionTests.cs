
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SocialWebIntelligence.Core.Entities;
using SocialWebIntelligence.Infrastructure.Collectors.CompetitorPrice;
using SocialWebIntelligence.Infrastructure.Collectors.Websites;
using SocialWebIntelligence.Infrastructure.Data;
using SocialWebIntelligence.Worker;
using System.Net;
using System.Text;

namespace SocialWebIntelligence.Tests;

/// <summary>
/// Integration test for the actual background Worker.
/// Verifies that a competitor product is collected and its
/// price observation is persisted by the worker execution cycle.
/// </summary>
public class WorkerExecutionTests
{
    [Fact]
    public async Task Worker_ShouldCollectAndPersistCompetitorProductPrice()
    {
        // Arrange: create a unique in-memory database for this test.
        var databaseName = $"WorkerTest_{Guid.NewGuid()}";

        var productHtml = """
        <!DOCTYPE html>
        <html>
        <head>
            <title>TestPro X1</title>

            <script type="application/ld+json">
            {
                "@context": "https://schema.org",
                "@type": "Product",
                "name": "TestPro X1",
                "brand": {
                    "@type": "Brand",
                    "name": "TestPro"
                },
                "sku": "TP-X1-128",
                "model": "X1",
                "offers": {
                    "@type": "Offer",
                    "price": "24999",
                    "priceCurrency": "INR",
                    "availability": "https://schema.org/InStock"
                }
            }
            </script>
        </head>
        <body>
            <h1>TestPro X1</h1>
        </body>
        </html>
        """;

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                // A long interval prevents another cycle during this test.
                ["Worker:CollectionIntervalMinutes"] = "360"
            })
            .Build();

        var services = new ServiceCollection();

        services.AddLogging();

        services.AddSingleton<IConfiguration>(configuration);

        // Use an isolated database instead of the real MariaDB database.
        services.AddDbContext<SocialWebIntelligenceDbContext>(
            options => options.UseInMemoryDatabase(databaseName));

        // Return controlled HTML instead of making an external HTTP request.
        services.AddSingleton<HttpClientWebsiteContentProvider>(_ =>
        {
            var handler = new FakeHttpMessageHandler(productHtml);
            var httpClient = new HttpClient(handler);

            var logger = LoggerFactory
           .Create(builder => { })
           .CreateLogger<HttpClientWebsiteContentProvider>();

            return new HttpClientWebsiteContentProvider(httpClient,logger);
        });

        // Register the actual production services used by Worker.cs.
        services.AddTransient<HtmlProductExtractor>();
        services.AddScoped<CompetitorPricePersistenceService>();
        services.AddScoped<WebsiteCollectionAttemptService>();

        using var serviceProvider = services.BuildServiceProvider();

        // Seed the competitor and its registered product.
        int competitorWebsiteId;
        int competitorProductId;

        using (var scope = serviceProvider.CreateScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<SocialWebIntelligenceDbContext>();

            await db.Database.EnsureCreatedAsync();

            var competitor = new Competitor
            {
                ClientId = 1,
                CompanyName = "Test Competitor",
                IsActive = true
            };

            var website = new CompetitorWebsite
            {
                WebsiteName = "Test Store",
                Url = "http://test-store.local",
                IsActive = true,
                Competitor = competitor
            };

            var product = new CompetitorProduct
            {
                ProductName = "TestPro X1",
                ProductUrl = "http://test-store.local/product.html",
                CompetitorWebsite = website
            };

            db.Competitors.Add(competitor);
            db.CompetitorWebsites.Add(website);
            db.CompetitorProducts.Add(product);

            await db.SaveChangesAsync();

            competitorWebsiteId = website.Id;
            competitorProductId = product.Id;
        }

        // Create the actual BackgroundService instance.
        var worker = new SocialWebIntelligence.Worker.Worker(
            serviceProvider.GetRequiredService<IServiceScopeFactory>(),
            serviceProvider.GetRequiredService<ILogger<SocialWebIntelligence.Worker.Worker>>(),
            configuration);

        try
        {
            // Act: start the real worker execution loop.
            await worker.StartAsync(CancellationToken.None);

            // Wait until the collection attempt and price observation
            // have both been written to the test database.
            var deadline = DateTime.UtcNow.AddSeconds(10);

            bool collectionCompleted = false;

            while (DateTime.UtcNow < deadline)
            {
                using var verificationScope =
                    serviceProvider.CreateScope();

                var verificationDb = verificationScope.ServiceProvider
                    .GetRequiredService<SocialWebIntelligenceDbContext>();

                bool attemptExists =
                    await verificationDb.WebsiteCollectionAttempts
                        .AnyAsync(x =>
                            x.CompetitorWebsiteId == competitorWebsiteId);

                bool observationExists =
                    await verificationDb.CompetitorPriceObservations
                        .AnyAsync(x =>
                            x.CompetitorProductId == competitorProductId);

                if (attemptExists && observationExists)
                {
                    collectionCompleted = true;
                    break;
                }

                await Task.Delay(100);
            }

            // Assert: the worker must complete both persistence operations.
            Assert.True(
                collectionCompleted,
                "Worker did not complete competitor price collection within 10 seconds.");

            using var resultScope = serviceProvider.CreateScope();

            var resultDb = resultScope.ServiceProvider
                .GetRequiredService<SocialWebIntelligenceDbContext>();

            var attempt = await resultDb.WebsiteCollectionAttempts
                .FirstAsync(x =>
                    x.CompetitorWebsiteId == competitorWebsiteId);

            var observation = await resultDb.CompetitorPriceObservations
                .FirstAsync(x =>
                    x.CompetitorProductId == competitorProductId);

            Assert.Equal(200, attempt.StatusCode);
            Assert.Equal("Accessible", attempt.AccessibilityStatus);

            Assert.Equal(24999m, observation.SellingPrice);
            Assert.Equal("INR", observation.Currency);
            Assert.Equal("InStock", observation.Availability);
            Assert.Equal("Initial", observation.PriceChangeType);
        }
        finally
        {
            // Always stop the background service after the test.
            await worker.StopAsync(CancellationToken.None);
        }
    }

    /// <summary>
    /// Supplies predefined HTML to HttpClient without accessing the internet.
    /// </summary>
    private sealed class FakeHttpMessageHandler : HttpMessageHandler
    {
        private readonly string _html;

        public FakeHttpMessageHandler(string html)
        {
            _html = html;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    _html,
                    Encoding.UTF8,
                    "text/html"),

                RequestMessage = request
            };

            return Task.FromResult(response);
        }
    }
}
