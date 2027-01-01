using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SocialWebIntelligence.Infrastructure.Collectors.CompetitorPrice;
using SocialWebIntelligence.Infrastructure.Collectors.SocialMedia.YouTube;
using SocialWebIntelligence.Infrastructure.Collectors.Websites;
using SocialWebIntelligence.Infrastructure.Collectors.WebSites;
using SocialWebIntelligence.Infrastructure.Data;
using SocialWebIntelligence.Infrastructure.Identity;
using SocialWebIntelligence.Infrastructure.Services.SocialMedia.YouTube;
using SocialWebIntelligence.Infrastructure.SocialMedia.Security;
using SocialWebIntelligence.Web.Identity;
using System.Net;


var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection");

builder.Services.AddDbContext<SocialWebIntelligenceDbContext>(options =>
    options.UseMySql(
        connectionString,
        ServerVersion.AutoDetect(connectionString)
    ));
//Dependency Injection separates the responsibility of using a dependency from the responsibility of creating and managing that dependency.
//Registration Lifetime	Meaning
//AddTransient	Transient	New instance whenever requested
//AddScoped	Scoped	One instance per HTTP request scope
//AddSingleton	Singleton	One shared instance for the application lifetime
//AddHttpClient	Typed HTTP client	Creates a typed client with managed HTTP handler lifecycle

//We chose transient for the stateless extractor and typed HTTP clients for the two services that perform HTTP operations.

//builder.Services.AddHttpClient<WebsitePageDiscoveryService>();
builder.Services.AddTransient<ContactInformationExtractor>();
//builder.Services.AddHttpClient<WebsitePageDiscoveryService>(client =>
//{
//    client.Timeout = TimeSpan.FromSeconds(30);

//    client.DefaultRequestHeaders.UserAgent.ParseAdd(
//        "SocialWebIntelligence/1.0");
//});

builder.Services.AddScoped<WebsitePageDiscoveryService>();

//builder.Services.AddHttpClient<WebsiteContactCollectionService>(client =>
//{
//    client.Timeout = TimeSpan.FromSeconds(30);

//    client.DefaultRequestHeaders.UserAgent.ParseAdd(
//        "SocialWebIntelligence/1.0");
//});

builder.Services.AddScoped<WebsiteContactCollectionService>();


// Register the About extractor so it can be injected into the collector.
builder.Services.AddTransient<AboutInformationExtractor>();

// Use a typed HttpClient to provide timeout and User-Agent configuration.
builder.Services.AddHttpClient<AboutPageCollectionService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.UserAgent.ParseAdd(
        "SocialWebIntelligence/1.0");
});

//builder.Services.AddDbContext<SocialWebIntelligenceDbContext>(options =>
//    options.UseMySql(
//        connectionString,
//        ServerVersion.AutoDetect(connectionString)
//    ));


//AddIdentity: Registers user and role management services.

//AddEntityFrameworkStores: Uses your existing MariaDB DbContext to store users, roles, claims and login-related data.

//AddDefaultTokenProviders: Enables token generation for features such as password reset and email confirmation.

//LoginPath: Redirects unauthenticated users to our future custom login page.

//AccessDeniedPath: Defines where users go when they lack permission.

// ASP.NET Core Identity configuration
builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>()
    .AddEntityFrameworkStores<SocialWebIntelligenceDbContext>()
    .AddDefaultTokenProviders();

// Configure authentication cookie paths
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.SlidingExpiration = true;
});

// Persistence service uses EF Core DbContext, not HttpClient.
builder.Services.AddScoped<AboutPagePersistenceService>();

builder.Services.AddScoped<NewsInformationExtractor>();

builder.Services.AddScoped<NewsPageCollectionService>();

builder.Services.AddScoped<NewsPagePersistenceService>();

builder.Services.AddScoped<NewsArticleDiscoveryService>();

builder.Services.AddScoped<WebsiteCollectionPersistenceService>();

builder.Services.AddScoped<GeneralPageInformationExtractor>();

builder.Services.AddHttpClient<GeneralPageCollectionService>();

builder.Services.AddScoped<GeneralPagePersistenceService>();

builder.Services.AddScoped<
    IUserClaimsPrincipalFactory<ApplicationUser>,
    ApplicationUserClaimsPrincipalFactory>();


builder.Services.AddTransient<YouTubeCdpBrowserProvider>();

//builder.Services.AddHttpClient<HttpClientWebsiteContentProvider>();

//builder.Services.AddHttpClient<HttpClientWebsiteContentProvider>(client =>
//{
//    client.Timeout = TimeSpan.FromSeconds(30);

//    //client.DefaultRequestHeaders.UserAgent.ParseAdd(
//    //    "SocialWebIntelligence/1.0");

//    client.DefaultRequestHeaders.UserAgent.ParseAdd(
//    "Mozilla/5.0");
//});

builder.Services.AddHttpClient<HttpClientWebsiteContentProvider>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);

    //client.DefaultRequestHeaders.UserAgent.ParseAdd(
    //    "Mozilla/5.0");

    // Identify the application rather than impersonating a browser.
    client.DefaultRequestHeaders.UserAgent.ParseAdd(
        "SocialWebIntelligence/1.0");

    client.DefaultRequestHeaders.Accept.ParseAdd(
        "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");

    client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(
        "en-US,en;q=0.9");
})
.ConfigurePrimaryHttpMessageHandler(() =>
{
    // Maintain cookies between requests, similar to requests.Session().
    return new HttpClientHandler
    {
        UseCookies = false,
        //CookieContainer = new CookieContainer(),
        AllowAutoRedirect = true
    };
});


builder.Services.AddScoped<WebsiteCollectionAttemptService>();

builder.Services.AddTransient<CdpWebsiteContentProvider>();


// Registers the static HTML product extractor.
// Transient lifetime is appropriate because the extractor
// has no state that needs to be maintained between requests.
builder.Services.AddTransient<HtmlProductExtractor>();

builder.Services.AddScoped<CompetitorPricePersistenceService>();

//builder.Services.AddHttpClient<PlaywrightWebsiteContentProvider>();
builder.Services.AddTransient<PlaywrightWebsiteContentProvider>();

builder.Services.AddTransient<
    IPlaywrightWebsiteContentProvider,
    PlaywrightWebsiteContentProvider>();

builder.Services.AddTransient<HybridWebsiteContentProvider>();

builder.Services.AddTransient<IWebsiteContentProvider>(provider =>
    provider.GetRequiredService<HybridWebsiteContentProvider>());

// Registers the contact information normalizer.
// Transient lifetime is suitable because this class has no internal state.
builder.Services.AddTransient<ContactInformationNormalizer>();

// Persists extracted YouTube channel profiles.
// Scoped lifetime matches the DbContext lifetime.
builder.Services.AddScoped<YouTubeChannelPersistenceService>();


// Extracts structured channel profile information from captured YouTube HTML.
// Kept separate from browser automation so the parser can be reused.
builder.Services.AddTransient<YouTubeChannelExtractionService>();

// Discovers publicly visible regular videos and Shorts from YouTube channels.
builder.Services.AddTransient<YouTubeVideoDiscoveryService>();

// Configure ASP.NET Core Data Protection.
// The application name ensures that the application uses a consistent
// protection purpose across its instances.

// Persists discovered YouTube videos against their channel profiles.
builder.Services.AddScoped<YouTubeVideoPersistenceService>();


// Persists discovered YouTube videos against their channel profiles.
builder.Services.AddScoped<YouTubeVideoPersistenceService>();
builder.Services.AddDataProtection().SetApplicationName("SocialWebIntelligence");





// Register the social media token protection service.
// Singleton lifetime is suitable because the service is stateless
// and IDataProtector can be reused safely.
builder.Services.AddSingleton<ISocialTokenProtectionService, SocialTokenProtectionService>();




// Add services to the container.
builder.Services.AddControllersWithViews();

var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var roleManager = scope.ServiceProvider
        .GetRequiredService<RoleManager<IdentityRole>>();

    await IdentitySeeder.SeedRolesAsync(roleManager);

    var userManager = scope.ServiceProvider
    .GetRequiredService<UserManager<ApplicationUser>>();

    await IdentitySeeder.SeedPlatformAdminAsync(
        userManager,
        roleManager,
        scope.ServiceProvider.GetRequiredService<IConfiguration>());


    //var configuration = scope.ServiceProvider
    //    .GetRequiredService<IConfiguration>();

    //var newPassword = configuration["AdminPasswordReset:NewPassword"];

    //if (!string.IsNullOrWhiteSpace(newPassword))
    //{
    //    var admin = await userManager.FindByEmailAsync(
    //        "admin@yourdomain.com");

    //    if (admin == null)
    //        throw new InvalidOperationException("PlatformAdmin not found.");

    //    var token = await userManager.GeneratePasswordResetTokenAsync(admin);

    //    var result = await userManager.ResetPasswordAsync(
    //        admin, token, newPassword);

    //    if (!result.Succeeded)
    //    {
    //        var errors = string.Join(", ",
    //            result.Errors.Select(x => x.Description));

    //        throw new InvalidOperationException(
    //            $"Password reset failed: {errors}");
    //    }

    //    Console.WriteLine("PlatformAdmin password reset successfully.");
    //}

}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();



//Identifies which endpoint the request targets.
app.UseRouting();

//Checks the authentication cookie and identifies the logged-in user.
app.UseAuthentication();
//Checks whether that user has permission to access the endpoint.
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
