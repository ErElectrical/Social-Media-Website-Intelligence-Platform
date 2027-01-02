
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SocialWebIntelligence.Core.DTOs;
using SocialWebIntelligence.Core.Entities;
using SocialWebIntelligence.Infrastructure.Identity;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory.Database;

namespace SocialWebIntelligence.Infrastructure.Data;

public class SocialWebIntelligenceDbContext : IdentityDbContext<ApplicationUser>
{
    public SocialWebIntelligenceDbContext(
        DbContextOptions<SocialWebIntelligenceDbContext> options)
        : base(options)
    {
    }

    public DbSet<MonitoredSource> MonitoredSources =>
        Set<MonitoredSource>();
    public DbSet<WebsiteCollection> WebsiteCollections =>
    Set<WebsiteCollection>();

    public DbSet<WebsiteCollectionChange> WebsiteCollectionChanges =>
    Set<WebsiteCollectionChange>();

    public DbSet<SocialMediaAccount> SocialMediaAccounts =>
    Set<SocialMediaAccount>();

    // Competitor Price Intelligence entities
    public DbSet<Competitor> Competitors => Set<Competitor>();

    public DbSet<CompetitorWebsite> CompetitorWebsites =>
        Set<CompetitorWebsite>();

    /// <summary>
    /// Historical accessibility and collection attempts for competitor websites.
    /// </summary>
    public DbSet<WebsiteCollectionAttempt> WebsiteCollectionAttempts =>
        Set<WebsiteCollectionAttempt>();

    /// <summary>
    /// Products discovered from competitor websites.
    /// </summary>
    public DbSet<CompetitorProduct> CompetitorProducts =>
        Set<CompetitorProduct>();

    /// <summary>
    /// Historical price observations for competitor products.
    /// </summary>
    public DbSet<CompetitorPriceObservation> CompetitorPriceObservations =>
        Set<CompetitorPriceObservation>();

    public DbSet<Client> Clients => Set<Client>();

    public DbSet<YouTubeChannelProfile> YouTubeChannelProfiles =>
    Set<YouTubeChannelProfile>();

    /// <summary>
    /// Videos discovered from registered YouTube channels.
    /// </summary>
    public DbSet<YouTubeVideo> YouTubeVideos =>
        Set<YouTubeVideo>();

    /// <summary>
    /// Stores collection execution history for registered social media accounts.
    /// Each record represents one complete collection attempt.
    /// </summary>
    public DbSet<SocialMediaCollectionAttempt> SocialMediaCollectionAttempts
        => Set<SocialMediaCollectionAttempt>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<MonitoredSource>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.Property(x => x.CompanyName)
                .HasMaxLength(200)
                .IsRequired();

            entity.Property(x => x.Url)
                .HasMaxLength(2048)
                .IsRequired();

            entity.Property(x => x.Platform)
                .HasConversion<string>()
                .HasMaxLength(30);

            entity.HasIndex(x => new
            {
                x.ClientId,
                x.CompanyName,
                x.Platform,
                x.Url
            }).IsUnique();

            entity.HasOne<Client>()
            .WithMany()
            .HasForeignKey(x => x.ClientId)
            .OnDelete(DeleteBehavior.Restrict);
            });

        modelBuilder.Entity<WebsiteCollection>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.Property(x => x.PageUrl)
                .HasMaxLength(2048)
                .IsRequired();

            entity.Property(x => x.PageTitle)
                .HasMaxLength(500);

            entity.Property(x => x.PageType)
                .HasMaxLength(50)
                .IsRequired();

            entity.Property(x => x.ExtractedDataJson)
                .HasColumnType("longtext");

            entity.Property(x => x.ContentHash)
                .HasMaxLength(64);

            entity.Property(x => x.ErrorMessage)
                .HasColumnType("text");

            entity.HasOne<MonitoredSource>()
                .WithMany()
                .HasForeignKey(x => x.MonitoredSourceId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(x => x.MonitoredSourceId);
            entity.HasIndex(x => x.ContentHash);
        });

        modelBuilder.Entity<WebsiteCollectionChange>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.Property(x => x.Field)
                .HasMaxLength(150)
                .IsRequired();

            entity.Property(x => x.ChangeType)
                .HasMaxLength(20)
                .IsRequired();

            // Old and new values may contain long website paragraphs.
            entity.Property(x => x.OldValue)
                .HasColumnType("longtext");

            entity.Property(x => x.NewValue)
                .HasColumnType("longtext");

            entity.HasOne<WebsiteCollection>()
                .WithMany()
                .HasForeignKey(x => x.WebsiteCollectionId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(x => x.WebsiteCollectionId);
        });

        // Client company configuration
        modelBuilder.Entity<Client>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.Property(x => x.CompanyName)
                .HasMaxLength(200)
                .IsRequired();

            entity.Property(x => x.CreatedAt)
                .IsRequired();

            entity.HasIndex(x => x.CompanyName);
        });

        // Application user configuration
        // //Why DeleteBehavior.Restrict?

        //If a company has employee accounts, the database won't allow that company to be deleted while those accounts reference it.
        //This helps prevent accidental loss of tenant relationships.
        modelBuilder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(x => x.DisplayName)
                .HasMaxLength(150);

            // A user can optionally belong to a client.
            // PlatformAdmin accounts will have a null ClientId.
            entity.HasOne<Client>()
                .WithMany()
                .HasForeignKey(x => x.ClientId)
                .OnDelete(DeleteBehavior.Restrict);
        });


        modelBuilder.Entity<SocialMediaAccount>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.Property(x => x.Platform)
                .HasMaxLength(30)
                .IsRequired();

            entity.Property(x => x.AccountType)
                .HasMaxLength(20)
                .IsRequired();

            entity.Property(x => x.AccountName)
                .HasMaxLength(200)
                .IsRequired();

            entity.Property(x => x.ProfileUrl)
                .HasMaxLength(2048)
                .IsRequired();

            // PlatformAccountId is optional until platform-specific
            // identification is implemented.
            entity.Property(x => x.PlatformAccountId)
                .HasMaxLength(100);

            // Tokens are optional because public profiles can be registered
            // without OAuth authorization.
            entity.Property(x => x.AccessTokenEncrypted)
                .HasColumnType("longtext");

            entity.Property(x => x.Description)
                .HasMaxLength(500);

            entity.HasOne<Client>()
                .WithMany()
                .HasForeignKey(x => x.ClientId)
                .OnDelete(DeleteBehavior.Restrict);

            // Prevent duplicate platform IDs within the same tenant.
            entity.HasIndex(x => new
            {
                x.ClientId,
                x.Platform,
                x.PlatformAccountId
            }).IsUnique();

            // Prevent the same profile URL from being registered twice
            // under the same client and platform.
            entity.HasIndex(x => new
            {
                x.ClientId,
                x.Platform,
                x.ProfileUrl
            }).IsUnique();
        });



        // Competitor company configuration
        modelBuilder.Entity<Competitor>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.Property(x => x.CompanyName)
                .HasMaxLength(200)
                .IsRequired();

            entity.Property(x => x.Description)
                .HasMaxLength(1000);

            entity.Property(x => x.CreatedAt)
                .IsRequired();

            // A client cannot register the same competitor name twice.
            entity.HasIndex(x => new
            {
                x.ClientId,
                x.CompanyName
            }).IsUnique();

            // Every competitor belongs to an existing client.
            entity.HasOne<Client>()
                .WithMany()
                .HasForeignKey(x => x.ClientId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // Competitor website configuration
        modelBuilder.Entity<CompetitorWebsite>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.Property(x => x.WebsiteName)
                .HasMaxLength(200)
                .IsRequired();

            entity.Property(x => x.Url)
                .HasMaxLength(2048)
                .IsRequired();

            entity.Property(x => x.CreatedAt)
                .IsRequired();

            // Prevent duplicate website URLs for the same competitor.
            entity.HasIndex(x => new
            {
                x.CompetitorId,
                x.Url
            }).IsUnique();

            // Each website belongs to one competitor.
            // Restrict prevents accidental deletion of a competitor
            // while its websites are still registered.
            entity.HasOne(x => x.Competitor)
                .WithMany(x => x.Websites)
                .HasForeignKey(x => x.CompetitorId)
                .OnDelete(DeleteBehavior.Restrict);
        });


        // -------------------------------------------------------
        // Competitor Product Configuration
        // -------------------------------------------------------
        modelBuilder.Entity<CompetitorProduct>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.Property(x => x.ProductName)
                .HasMaxLength(500)
                .IsRequired();

            entity.Property(x => x.SKU)
                .HasMaxLength(150);

            entity.Property(x => x.Brand)
                .HasMaxLength(200);

            entity.Property(x => x.Model)
                .HasMaxLength(200);

            entity.Property(x => x.ProductUrl)
                .HasMaxLength(2048)
                .IsRequired();

            // A product URL must be unique within its competitor website.
            entity.HasIndex(x => new
            {
                x.CompetitorWebsiteId,
                x.ProductUrl
            }).IsUnique();

            // Restrict deletion to preserve product and price history.
            entity.HasOne(x => x.CompetitorWebsite)
                .WithMany()
                .HasForeignKey(x => x.CompetitorWebsiteId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // -------------------------------------------------------
        // Competitor Price Observation Configuration
        // -------------------------------------------------------
        modelBuilder.Entity<CompetitorPriceObservation>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.Property(x => x.RegularPrice)
                .HasPrecision(18, 2);

            entity.Property(x => x.SellingPrice)
                .HasPrecision(18, 2);

            entity.Property(x => x.Currency)
                .HasMaxLength(3)
                .IsRequired();

            entity.Property(x => x.Availability)
                .HasMaxLength(30)
                .IsRequired();

            entity.Property(x => x.ExtractionMethod)
                .HasMaxLength(50)
                .IsRequired();

            // One product can have many historical price observations.
            entity.HasOne(x => x.CompetitorProduct)
                .WithMany(x => x.PriceObservations)
                .HasForeignKey(x => x.CompetitorProductId)
                .OnDelete(DeleteBehavior.Restrict);


            // Store price comparison values with consistent decimal precision.
            entity.Property(x => x.PreviousSellingPrice)
                .HasPrecision(18, 2);

            entity.Property(x => x.PriceChangeAmount)
                .HasPrecision(18, 2);

            // Four decimal places provide better accuracy for percentage calculations.
            entity.Property(x => x.PriceChangePercentage)
                .HasPrecision(18, 4);

            entity.Property(x => x.PriceChangeType)
                .HasMaxLength(20)
                .IsRequired();


            // Supports efficient retrieval of price history by date.
            entity.HasIndex(x => new
            {
                x.CompetitorProductId,
                x.CollectedAt
            });
        });

        // -------------------------------------------------------
        // Website Collection Attempt Configuration
        // -------------------------------------------------------
        modelBuilder.Entity<WebsiteCollectionAttempt>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.Property(x => x.CollectionMethod)
                .HasMaxLength(30)
                .IsRequired();

            entity.Property(x => x.FinalUrl)
                .HasMaxLength(2048);

            entity.Property(x => x.AccessibilityStatus)
                .HasMaxLength(50)
                .IsRequired();

            entity.Property(x => x.FailureReason)
                .HasColumnType("text");

            entity.Property(x => x.CollectedAt)
                .IsRequired();

            entity.Property(x => x.ResponseTimeMs)
                .IsRequired();

            // Preserve collection history while a website exists.
            entity.HasOne(x => x.CompetitorWebsite)
                .WithMany(x => x.CollectionAttempts)
                .HasForeignKey(x => x.CompetitorWebsiteId)
                .OnDelete(DeleteBehavior.Restrict);

            // Supports retrieving collection history for a website.
            entity.HasIndex(x => new
            {
                x.CompetitorWebsiteId,
                x.CollectedAt
            });
        });


        // -------------------------------------------------------
        // YouTube Channel Profile Configuration
        // -------------------------------------------------------
        modelBuilder.Entity<YouTubeChannelProfile>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.Property(x => x.ChannelId)
                .HasMaxLength(100)
                .IsRequired();

            entity.Property(x => x.ChannelName)
                .HasMaxLength(200)
                .IsRequired();

            entity.Property(x => x.Handle)
                .HasMaxLength(100);

            entity.Property(x => x.ChannelUrl)
                .HasMaxLength(2048)
                .IsRequired();

            entity.Property(x => x.Description)
                .HasColumnType("longtext");

            entity.Property(x => x.ProfileImageUrl)
                .HasMaxLength(2048);

            entity.Property(x => x.BannerImageUrl)
                .HasMaxLength(2048);

            entity.Property(x => x.SubscriberCountDisplay)
                .HasMaxLength(50);

            entity.Property(x => x.VideoCountDisplay)
                .HasMaxLength(50);

            entity.Property(x => x.LastCollectedAt)
                .IsRequired();

            // One registered account has at most one latest YouTube profile.
            entity.HasOne(x => x.SocialMediaAccount)
                .WithOne()
                .HasForeignKey<YouTubeChannelProfile>(
                    x => x.SocialMediaAccountId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(x => x.SocialMediaAccountId)
                .IsUnique();

            // Channel IDs should not be duplicated across registered
            // accounts within the same platform.
            entity.HasIndex(x => x.ChannelId);
        });

        // -------------------------------------------------------
        // YouTube Video Configuration
        // -------------------------------------------------------
        modelBuilder.Entity<YouTubeVideo>(entity =>
        {
            // YouTube video IDs are globally unique and serve as the primary key.
            entity.HasKey(x => x.VideoId);

            entity.Property(x => x.VideoId)
                .HasMaxLength(50)
                .IsRequired();

            entity.Property(x => x.Title)
                .HasMaxLength(500)
                .IsRequired();

            entity.Property(x => x.Description)
                .HasColumnType("longtext");

            entity.Property(x => x.VideoUrl)
                .HasMaxLength(2048)
                .IsRequired();

            entity.Property(x => x.ThumbnailUrl)
                .HasMaxLength(2048);

            // Preserve discovered videos when the channel profile is updated.
            entity.HasOne(x => x.YouTubeChannelProfile)
                .WithMany()
                .HasForeignKey(x => x.YouTubeChannelProfileId)
                .OnDelete(DeleteBehavior.Restrict);

            // A channel must not contain duplicate records for the same video.
            

            // Supports retrieving the latest published videos of a channel.
            entity.HasIndex(x => new
            {
                x.YouTubeChannelProfileId,
                x.PublishedAt
            });
        });


        // Configure collection history for social media accounts.
        modelBuilder.Entity<SocialMediaCollectionAttempt>(entity =>
        {
            entity.HasKey(x => x.Id);

            // Each collection attempt belongs to one registered social media account.
            // Deleting an account also deletes its collection history.
            entity.HasOne(x => x.SocialMediaAccount)
                .WithMany()
                .HasForeignKey(x => x.SocialMediaAccountId)
                .OnDelete(DeleteBehavior.Cascade);

            // Supports efficient collection-history queries for an account.
            entity.HasIndex(x => new
            {
                x.SocialMediaAccountId,
                x.StartedAt
            });

            entity.Property(x => x.Status)
                .IsRequired()
                .HasMaxLength(30);

            entity.Property(x => x.FailureReason)
                .HasMaxLength(2000);
        });


    }
}
