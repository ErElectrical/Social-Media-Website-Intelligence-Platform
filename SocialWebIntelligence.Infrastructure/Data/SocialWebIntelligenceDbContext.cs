
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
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

    public DbSet<Client> Clients => Set<Client>();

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

            entity.Property(x => x.AccountName)
                .HasMaxLength(200)
                .IsRequired();

            entity.Property(x => x.PlatformAccountId)
                .HasMaxLength(100)
                .IsRequired();

            entity.Property(x => x.AccessTokenEncrypted)
                .HasColumnType("longtext")
                .IsRequired();

            entity.HasOne<Client>()
                .WithMany()
                .HasForeignKey(x => x.ClientId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(x => new
            {
                x.ClientId,
                x.Platform,
                x.PlatformAccountId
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

    }
}
