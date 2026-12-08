using Microsoft.EntityFrameworkCore;
using SocialWebIntelligence.Core.DTOs;
using SocialWebIntelligence.Core.Entities;
using SocialWebIntelligence.Infrastructure.Data;
using SocialWebIntelligence.Infrastructure.Collectors.Websites;

namespace SocialWebIntelligence.Tests;

public class WebsiteCollectionPersistenceTests
{
    private static async Task<SocialWebIntelligenceDbContext>
        CreateContextAsync()
    {
        var options = new DbContextOptionsBuilder<SocialWebIntelligenceDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        var context = new SocialWebIntelligenceDbContext(options);

        await context.MonitoredSources.AddAsync(new MonitoredSource
        {
            Id = 1,
            CompanyName = "Test Company",
            Platform = SourcePlatform.Website,
            Url = "https://test.com",
            IsActive = true
        });

        await context.SaveChangesAsync();

        return context;
    }

    private static WebsiteContactCollectionResult CreateResult(
    ContactInformation information,
    string hash,
    string pageUrl = "https://test.com/contact")
    {
        return new WebsiteContactCollectionResult
        {
            PageUrl = pageUrl,
            PageTitle = "Contact Us",
            HttpStatusCode = 200,
            ContentHash = hash,
            ContactInformation = information
        };
    }


    [Fact]
    public async Task DifferentContactPage_ShouldNotCompareAgainstAnotherPageSnapshot()
    {
        // Arrange
        await using var context = await CreateContextAsync();

        var normalizer = new ContactInformationNormalizer();

        var service = new WebsiteCollectionPersistenceService(
            context,
            normalizer);

        // First collection: Main contact page.
        await service.SaveAsync(
            1,
            CreateResult(
                new ContactInformation
                {
                    Emails = new() { "info@test.com" }
                },
                "hash-1",
                "https://test.com/contact"));

        // Act
        // Second collection: A different contact page.
        var result = await service.SaveAsync(
            1,
            CreateResult(
                new ContactInformation
                {
                    Emails = new() { "sales@test.com" }
                },
                "hash-2",
                "https://test.com/contact-us"));

        // Assert
        // A different page should be treated as a new collection.
        Assert.Equal(
            WebsiteCollectionSaveStatus.New,
            result.Status);

        // The new page's email should be reported as added,
        // not as a replacement for the previous page's email.
        Assert.Contains(result.Changes, x =>
            x.Field == "Email" &&
            x.ChangeType == "Added" &&
            x.NewValue == "sales@test.com");

        // Both pages should have independent historical snapshots.
        Assert.Equal(
            2,
            await context.WebsiteCollections.CountAsync());
    }


    [Fact]
    public async Task FirstCollection_ShouldReportAllValuesAsAdded()
    {
        await using var context = await CreateContextAsync();
        // Create the normalizer required by the persistence service.
        var normalizer = new ContactInformationNormalizer();

        // Create the persistence service with all required dependencies.
        var service = new WebsiteCollectionPersistenceService(
            context,
            normalizer);

        var information = new ContactInformation
        {
            Emails = new() { "info@test.com" },
            PhoneNumbers = new() { "9876543210" },
            Addresses = new() { "Delhi, India" }
        };

        var result = await service.SaveAsync(
            1, CreateResult(information, "hash-1"));

        Assert.Equal(WebsiteCollectionSaveStatus.New, result.Status);

        Assert.Contains(result.Changes, x =>
            x.Field == "Email" &&
            x.ChangeType == "Added" &&
            x.NewValue == "info@test.com");

        Assert.Contains(result.Changes, x =>
            x.Field == "PhoneNumber" &&
            x.ChangeType == "Added" &&
            x.NewValue == "9876543210");

        Assert.Contains(result.Changes, x =>
            x.Field == "Address" &&
            x.ChangeType == "Added" &&
            x.NewValue == "Delhi, India");
    }

    [Fact]
    public async Task ChangedEmail_ShouldReportRemovedAndAddedValues()
    {
        await using var context = await CreateContextAsync();

        // Create the normalizer required by the persistence service.
        var normalizer = new ContactInformationNormalizer();
        var service = new WebsiteCollectionPersistenceService(context, normalizer);

        await service.SaveAsync(1, CreateResult(
            new ContactInformation
            {
                Emails = new() { "info@test.com" }
            }, "hash-1"));

        var result = await service.SaveAsync(1, CreateResult(
            new ContactInformation
            {
                Emails = new() { "sales@test.com" }
            }, "hash-2"));

        Assert.Equal(WebsiteCollectionSaveStatus.Changed, result.Status);

        Assert.Contains(result.Changes, x =>
            x.Field == "Email" &&
            x.ChangeType == "Removed" &&
            x.OldValue == "info@test.com");

        Assert.Contains(result.Changes, x =>
            x.Field == "Email" &&
            x.ChangeType == "Added" &&
            x.NewValue == "sales@test.com");
    }

    [Fact]
    public async Task AddedPhoneNumber_ShouldReportAdded()
    {
        await using var context = await CreateContextAsync();
        var normalizer = new ContactInformationNormalizer();
        var service = new WebsiteCollectionPersistenceService(context, normalizer);

        await service.SaveAsync(1, CreateResult(
            new ContactInformation(), "hash-1"));

        var result = await service.SaveAsync(1, CreateResult(
            new ContactInformation
            {
                PhoneNumbers = new() { "9876543210" }
            }, "hash-2"));

        Assert.Contains(result.Changes, x =>
            x.Field == "PhoneNumber" &&
            x.ChangeType == "Added" &&
            x.NewValue == "9876543210");
    }

    [Fact]
    public async Task RemovedAddress_ShouldReportRemoved()
    {
        await using var context = await CreateContextAsync();
        var normalizer = new ContactInformationNormalizer();
        var service = new WebsiteCollectionPersistenceService(context, normalizer);

        await service.SaveAsync(1, CreateResult(
            new ContactInformation
            {
                Addresses = new() { "Delhi, India" }
            }, "hash-1"));

        var result = await service.SaveAsync(1, CreateResult(
            new ContactInformation(), "hash-2"));

        Assert.Contains(result.Changes, x =>
            x.Field == "Address" &&
            x.ChangeType == "Removed" &&
            x.OldValue == "Delhi, India");
    }

    [Fact]
    public async Task ChangedSocialLink_ShouldReportRemovedAndAdded()
    {
        await using var context = await CreateContextAsync();
        var normalizer = new ContactInformationNormalizer();
        var service = new WebsiteCollectionPersistenceService(context, normalizer);

        await service.SaveAsync(1, CreateResult(
            new ContactInformation
            {
                SocialLinks = new()
                {
                    ["Facebook"] = new() { "https://facebook.com/old" }
                }
            }, "hash-1"));

        var result = await service.SaveAsync(1, CreateResult(
            new ContactInformation
            {
                SocialLinks = new()
                {
                    ["Facebook"] = new() { "https://facebook.com/new" }
                }
            }, "hash-2"));

        Assert.Contains(result.Changes, x =>
            x.Field == "SocialLink.Facebook" &&
            x.ChangeType == "Removed" &&
            x.OldValue == "https://facebook.com/old");

        Assert.Contains(result.Changes, x =>
            x.Field == "SocialLink.Facebook" &&
            x.ChangeType == "Added" &&
            x.NewValue == "https://facebook.com/new");
    }

    [Fact]
    public async Task SameHash_ShouldReturnUnchangedWithoutInsertingSnapshot()
    {
        await using var context = await CreateContextAsync();
        var normalizer = new ContactInformationNormalizer();
        var service = new WebsiteCollectionPersistenceService(context, normalizer);

        var information = new ContactInformation
        {
            Emails = new() { "info@test.com" }
        };

        await service.SaveAsync(1, CreateResult(information, "hash-1"));

        var result = await service.SaveAsync(
            1, CreateResult(information, "hash-1"));

        Assert.Equal(WebsiteCollectionSaveStatus.Unchanged, result.Status);
        Assert.Empty(result.Changes);

        Assert.Equal(1, await context.WebsiteCollections.CountAsync());
    }

    [Fact]
    public async Task MultipleChanges_ShouldReportEveryDifference()
    {
        await using var context = await CreateContextAsync();
        var normalizer = new ContactInformationNormalizer();
        var service = new WebsiteCollectionPersistenceService(context, normalizer);

        await service.SaveAsync(1, CreateResult(
            new ContactInformation
            {
                Emails = new() { "old@test.com" },
                PhoneNumbers = new() { "1111111111" }
            }, "hash-1"));

        var result = await service.SaveAsync(1, CreateResult(
            new ContactInformation
            {
                Emails = new() { "new@test.com" },
                PhoneNumbers = new() { "2222222222" },
                Addresses = new() { "Mumbai, India" }
            }, "hash-2"));

        Assert.Equal(5, result.Changes.Count);
    }

    [Fact]
    public async Task ChangedEmail_ShouldPersistChangesAgainstNewSnapshot()
    {
        await using var context = await CreateContextAsync();
        var normalizer = new ContactInformationNormalizer();
        var service = new WebsiteCollectionPersistenceService(context, normalizer);

        // Save the original contact information.
        await service.SaveAsync(1, CreateResult(
            new ContactInformation
            {
                Emails = new() { "info@test.com" }
            }, "hash-1"));

        // Collect again after the email has changed.
        var result = await service.SaveAsync(1, CreateResult(
            new ContactInformation
            {
                Emails = new() { "sales@test.com" }
            }, "hash-2"));

        // Retrieve changes associated with the newly saved snapshot.
        var savedChanges = await context.WebsiteCollectionChanges
            .Where(x => x.WebsiteCollectionId == result.Collection.Id)
            .ToListAsync();

        Assert.Equal(2, savedChanges.Count);

        Assert.Contains(savedChanges, x =>
            x.Field == "Email" &&
            x.ChangeType == "Removed" &&
            x.OldValue == "info@test.com");

        Assert.Contains(savedChanges, x =>
            x.Field == "Email" &&
            x.ChangeType == "Added" &&
            x.NewValue == "sales@test.com");
    }

    [Fact]
    public async Task SameHash_ShouldNotCreateAdditionalChangeRecords()
    {
        await using var context = await CreateContextAsync();
        var normalizer = new ContactInformationNormalizer();
        var service = new WebsiteCollectionPersistenceService(context, normalizer);

        var information = new ContactInformation
        {
            Emails = new() { "info@test.com" }
        };

        await service.SaveAsync(1, CreateResult(information, "hash-1"));

        var changesBefore = await context.WebsiteCollectionChanges.CountAsync();

        await service.SaveAsync(1, CreateResult(information, "hash-1"));

        var changesAfter = await context.WebsiteCollectionChanges.CountAsync();

        Assert.Equal(changesBefore, changesAfter);
    }

    [Fact]
    public async Task FormattingOnlyChanges_ShouldNotCreateFalseChangeRecords()
    {
        // Arrange: Create an isolated database and persistence service.
        await using var context = await CreateContextAsync();

        var normalizer = new ContactInformationNormalizer();

        var service = new WebsiteCollectionPersistenceService(
            context,
            normalizer);

        // Save the original contact information.
        await service.SaveAsync(1, CreateResult(
            new ContactInformation
            {
                Emails = new() { "Info@Test.com" },
                Addresses = new() { "  10   Main Street, Delhi  " }
            },
            "hash-1"));

        // Act: Collect the same information with different formatting.
        var result = await service.SaveAsync(1, CreateResult(
            new ContactInformation
            {
                Emails = new() { "info@test.com" },
                Addresses = new() { "10 Main Street, Delhi" }
            },
            "hash-2"));

        // Assert: No actual contact information changes were detected.
        Assert.Equal(WebsiteCollectionSaveStatus.Changed, result.Status);
        Assert.Empty(result.Changes);

        // Verify that no additional change records were persisted.
        Assert.Equal(2, await context.WebsiteCollections.CountAsync());
        Assert.Equal(2, await context.WebsiteCollectionChanges.CountAsync());
    }

    [Fact]
    public async Task SaveAsync_ShouldPreserveOriginalValuesInSnapshotJson()
    {
        // Arrange: Create an isolated database and persistence service.
        await using var context = await CreateContextAsync();

        var normalizer = new ContactInformationNormalizer();

        var service = new WebsiteCollectionPersistenceService(
            context,
            normalizer);

        // These values intentionally contain formatting differences.
        var originalInformation = new ContactInformation
        {
            Emails = new() { "  Info@Test.com  " },
            Addresses = new() { "  10   Main Street, Delhi  " }
        };

        // Act: Save the original extracted information.
        var result = await service.SaveAsync(
            1,
            CreateResult(originalInformation, "hash-1"));

        // Read the saved snapshot JSON.
        var savedInformation =
            System.Text.Json.JsonSerializer.Deserialize<ContactInformation>(
                result.Collection.ExtractedDataJson,
                new System.Text.Json.JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

        // Assert: Original formatting must remain unchanged.
        Assert.NotNull(savedInformation);

        Assert.Equal(
            "  Info@Test.com  ",
            Assert.Single(savedInformation.Emails));

        Assert.Equal(
            "  10   Main Street, Delhi  ",
            Assert.Single(savedInformation.Addresses));
    }
}