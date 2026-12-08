
using SocialWebIntelligence.Core.DTOs;
using SocialWebIntelligence.Infrastructure.Collectors.Websites;

namespace SocialWebIntelligence.Tests;

/// <summary>
/// Unit tests for ContactInformationNormalizer.
///
/// These tests verify that extracted contact information is
/// standardized and duplicate values are removed correctly.
///
/// No database, HTTP request or external website is required.
/// </summary>
public class ContactInformationNormalizerTests
{
    // Create the normalizer that will be tested.
    // The class has no dependencies, so direct instantiation is sufficient.
    private readonly ContactInformationNormalizer _normalizer = new();

    [Fact]
    public void Normalize_DuplicateEmails_ReturnsUniqueEmails()
    {
        // Arrange:
        // The same email address appears with different casing
        // and unnecessary whitespace.
        var information = new ContactInformation
        {
            Emails = new List<string>
            {
                "INFO@ABC.COM",
                "info@abc.com",
                " info@abc.com ",
                "SALES@ABC.COM"
            }
        };

        // Act:
        // Normalize the extracted contact information.
        var result = _normalizer.Normalize(information);

        // Assert:
        // All variations of the same email should become one value.
        Assert.Equal(2, result.Emails.Count);

        Assert.Contains("info@abc.com", result.Emails);
        Assert.Contains("sales@abc.com", result.Emails);
    }

    [Fact]
    public void Normalize_EmailWithWhitespace_RemovesExtraWhitespace()
    {
        // Arrange:
        // Email addresses contain unnecessary leading and trailing spaces.
        var information = new ContactInformation
        {
            Emails = new List<string>
            {
                "  INFO@ABC.COM  "
            }
        };

        // Act:
        var result = _normalizer.Normalize(information);

        // Assert:
        // Whitespace is removed and the email is converted to lowercase.
        Assert.Single(result.Emails);
        Assert.Equal("info@abc.com", result.Emails[0]);
    }

    [Fact]
    public void Normalize_DuplicateAddresses_ReturnsUniqueAddresses()
    {
        // Arrange:
        // Multiple spaces and different casing should not create
        // duplicate address entries.
        var information = new ContactInformation
        {
            Addresses = new List<string>
            {
                "New   Delhi, India",
                "New Delhi, India",
                "  New Delhi, India  ",
                "Mumbai, India"
            }
        };

        // Act:
        var result = _normalizer.Normalize(information);

        // Assert:
        // The three variations of the Delhi address should be combined.
        Assert.Equal(2, result.Addresses.Count);

        Assert.Contains("New Delhi, India", result.Addresses);
        Assert.Contains("Mumbai, India", result.Addresses);
    }

    [Fact]
    public void Normalize_DuplicatePhoneNumbers_RemovesExactDuplicates()
    {
        // Arrange:
        // These entries become identical after whitespace normalization.
        var information = new ContactInformation
        {
            PhoneNumbers = new List<string>
            {
                "+91 98765 43210",
                " +91 98765 43210 ",
                "+91-98765-43210"
            }
        };

        // Act:
        var result = _normalizer.Normalize(information);

        // Assert:
        // The first two entries become identical.
        // The hyphenated number remains separate because
        // advanced phone-number normalization is not implemented yet.
        Assert.Equal(2, result.PhoneNumbers.Count);

        Assert.Contains("+91 98765 43210", result.PhoneNumbers);
        Assert.Contains("+91-98765-43210", result.PhoneNumbers);
    }

    [Fact]
    public void Normalize_DuplicateSocialLinks_ReturnsUniqueLinks()
    {
        // Arrange:
        // The same LinkedIn URL is supplied twice.
        var information = new ContactInformation
        {
            SocialLinks = new Dictionary<string, List<string>>
            {
                {
                    "LinkedIn",
                    new List<string>
                    {
                        "https://linkedin.com/company/abc",
                        "https://linkedin.com/company/abc"
                    }
                }
            }
        };

        // Act:
        var result = _normalizer.Normalize(information);

        // Assert:
        // Duplicate social media URLs should be removed.
        Assert.Single(result.SocialLinks);

        Assert.Single(result.SocialLinks["LinkedIn"]);

        Assert.Equal(
            "https://linkedin.com/company/abc",
            result.SocialLinks["LinkedIn"][0]);
    }

    [Fact]
    public void Normalize_PlatformNamesWithDifferentCasing_MergesLinks()
    {
        // Arrange:
        // Dictionary keys are case-sensitive by default.
        // Therefore, LinkedIn and LINKEDIN can exist as separate keys.
        var information = new ContactInformation
        {
            SocialLinks = new Dictionary<string, List<string>>
            {
                {
                    "LinkedIn",
                    new List<string>
                    {
                        "https://linkedin.com/company/abc"
                    }
                },
                {
                    "LINKEDIN",
                    new List<string>
                    {
                        "https://linkedin.com/company/abc",
                        "https://linkedin.com/company/xyz"
                    }
                }
            }
        };

        // Act:
        var result = _normalizer.Normalize(information);

        // Assert:
        // Both platform entries should be merged into one dictionary key.
        Assert.Single(result.SocialLinks);

        // The duplicate ABC link should appear only once.
        Assert.Equal(2, result.SocialLinks["LinkedIn"].Count);

        Assert.Contains(
            "https://linkedin.com/company/abc",
            result.SocialLinks["LinkedIn"]);

        Assert.Contains(
            "https://linkedin.com/company/xyz",
            result.SocialLinks["LinkedIn"]);
    }

    [Fact]
    public void Normalize_EmptyContactInformation_ReturnsEmptyCollections()
    {
        // Arrange:
        // Create a contact information object without extracted values.
        var information = new ContactInformation();

        // Act:
        var result = _normalizer.Normalize(information);

        // Assert:
        // The normalizer should safely handle empty collections.
        Assert.Empty(result.Emails);
        Assert.Empty(result.PhoneNumbers);
        Assert.Empty(result.Addresses);
        Assert.Empty(result.SocialLinks);
    }

    [Fact]
    public void Normalize_DoesNotModifyOriginalInformation()
    {
        // Arrange:
        // Preserve the original extracted values for comparison.
        var information = new ContactInformation
        {
            Emails = new List<string>
            {
                " INFO@ABC.COM "
            },
            Addresses = new List<string>
            {
                "New   Delhi, India"
            }
        };

        // Act:
        var result = _normalizer.Normalize(information);

        // Assert:
        // The original object must remain unchanged.
        // This is important because historical snapshots should preserve
        // the actual values extracted from the website.
        Assert.Equal(" INFO@ABC.COM ", information.Emails[0]);

        Assert.Equal(
            "New   Delhi, India",
            information.Addresses[0]);

        // The returned object should contain normalized values.
        Assert.Equal("info@abc.com", result.Emails[0]);

        Assert.Equal(
            "New Delhi, India",
            result.Addresses[0]);
    }

    [Fact]
    public void Normalize_NullCollections_ReturnsEmptyCollections()
    {
        // Arrange:
        // Simulate missing collections in the extracted DTO.
        var information = new ContactInformation
        {
            Emails = null!,
            PhoneNumbers = null!,
            Addresses = null!,
            SocialLinks = null!
        };

        // Act:
        var result = _normalizer.Normalize(information);

        // Assert:
        // Null collections should not cause NullReferenceException.
        Assert.Empty(result.Emails);
        Assert.Empty(result.PhoneNumbers);
        Assert.Empty(result.Addresses);
        Assert.Empty(result.SocialLinks);
    }
}
