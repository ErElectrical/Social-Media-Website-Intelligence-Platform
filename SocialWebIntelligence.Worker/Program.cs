using Microsoft.EntityFrameworkCore;
using SocialWebIntelligence.Infrastructure.Collectors.Websites;
using SocialWebIntelligence.Infrastructure.Collectors.WebSites;
using SocialWebIntelligence.Infrastructure.Data;
using SocialWebIntelligence.Worker;
using Microsoft.Extensions.DependencyInjection;

var builder = Host.CreateApplicationBuilder(args);

// Read the same connection string used by the Web application.
var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection");

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "DefaultConnection is missing from Worker configuration.");
}

// Register MariaDB DbContext.
builder.Services.AddDbContext<SocialWebIntelligenceDbContext>(options =>
    options.UseMySql(
        connectionString,
        ServerVersion.AutoDetect(connectionString)));

// Register contact extraction services.
builder.Services.AddTransient<ContactInformationExtractor>();
builder.Services.AddTransient<ContactInformationNormalizer>();

// Register website discovery and collection services.
builder.Services.AddScoped<WebsitePageDiscoveryService>();
builder.Services.AddScoped<WebsiteContactCollectionService>();
builder.Services.AddScoped<WebsiteCollectionPersistenceService>();

// Register HTTP content provider.
builder.Services.AddHttpClient<HttpClientWebsiteContentProvider>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);

    client.DefaultRequestHeaders.UserAgent.ParseAdd(
        "SocialWebIntelligence/1.0");
});

// Register Playwright and hybrid providers.
builder.Services.AddTransient<PlaywrightWebsiteContentProvider>();
builder.Services.AddTransient<HybridWebsiteContentProvider>();

builder.Services.AddTransient<IWebsiteContentProvider>(provider =>
    provider.GetRequiredService<HybridWebsiteContentProvider>());

// Register Worker.
builder.Services.AddHostedService<Worker>();

var host = builder.Build();

host.Run();