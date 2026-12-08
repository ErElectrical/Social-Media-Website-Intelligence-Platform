
using SocialWebIntelligence.Core.DTOs;
using System.Text.RegularExpressions;

namespace SocialWebIntelligence.Infrastructure.Collectors.Websites;

/// <summary>
/// Normalizes contact information extracted from company websites.
///
/// The purpose of this class is to make extracted contact information
/// consistent before comparing it with previously collected information.
///
/// Examples:
/// INFO@ABC.COM and info@abc.com should be treated as the same email.
/// Multiple spaces in an address should be reduced to a single space.
/// Duplicate social media links should be removed.
///
/// IMPORTANT:
/// This class does not modify the original ContactInformation object.
/// It creates and returns a new normalized object.
/// </summary>
public  class ContactInformationNormalizer
{
    /// <summary>
    /// Normalizes all contact information categories.
    ///
    /// This method acts as the main entry point for normalization.s
    /// It delegates the actual work to separate methods for emails,
    /// phone numbers, addresses and social media links.
    /// </summary>
    /// <param name="information">
    /// Original contact information extracted from a website.
    /// </param>
    /// <returns>
    /// A new ContactInformation object containing normalized values.
    /// </returns>
    public ContactInformation Normalize(ContactInformation information)
    {
        // Prevent processing a null object.
        ArgumentNullException.ThrowIfNull(information);

        // Create a new object so that the original extracted information
        // remains unchanged and can be preserved in historical snapshots.
        return new ContactInformation
        {
            // Email addresses are case-insensitive for comparison purposes.
            Emails = NormalizeEmails(information.Emails),

            // At this stage, phone numbers receive whitespace cleanup
            // and exact duplicate removal.
            // Country-code-aware phone normalization will be implemented separately.
            PhoneNumbers = NormalizeTextValues(
                information.PhoneNumbers),

            // Addresses receive whitespace cleanup and duplicate removal.
            // We do not change punctuation or address components because
            // doing so could accidentally alter meaningful address details.
            Addresses = NormalizeTextValues(
                information.Addresses),

            // Normalize platform names and remove duplicate social links.
            SocialLinks = NormalizeSocialLinks(
                information.SocialLinks)
        };
    }

    /// <summary>
    /// Normalizes email addresses.
    ///
    /// Operations:
    /// 1. Remove null, empty and whitespace-only values.
    /// 2. Remove leading and trailing whitespace.
    /// 3. Convert email addresses to lowercase.
    /// 4. Remove duplicate email addresses.
    /// 5. Sort the resulting values for consistent comparison.
    ///
    /// Example:
    /// " INFO@ABC.COM " becomes "info@abc.com".
    /// </summary>
    private static List<string> NormalizeEmails(
        IEnumerable<string>? emails)
    {
        return (emails ?? Enumerable.Empty<string>())
            // Ignore invalid empty collection entries.
            .Where(x => !string.IsNullOrWhiteSpace(x))

            // Remove unnecessary whitespace and normalize casing.
            .Select(x => x.Trim().ToLowerInvariant())

            // Email addresses are compared without considering letter casing.
            .Distinct(StringComparer.OrdinalIgnoreCase)

            // Sorting provides a predictable order for comparisons and storage.
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)

            .ToList();
    }

    /// <summary>
    /// Performs basic text normalization on a collection of values.
    ///
    /// This method is shared by phone numbers and physical addresses.
    ///
    /// Operations:
    /// 1. Ignore empty values.
    /// 2. Remove leading and trailing whitespace.
    /// 3. Replace consecutive whitespace characters with one space.
    /// 4. Remove duplicate values without considering letter casing.
    /// 5. Sort the resulting collection.
    ///
    /// NOTE:
    /// This method does not remove phone number punctuation.
    /// For example, "+91-9876543210" and "+91 9876543210"
    /// are not considered identical yet.
    /// </summary>
    private static List<string> NormalizeTextValues(
        IEnumerable<string>? values)
    {
        return (values ?? Enumerable.Empty<string>())

            // Ignore null, empty and whitespace-only entries.
            .Where(x => !string.IsNullOrWhiteSpace(x))

            // Standardize whitespace without changing the actual content.
            .Select(NormalizeWhitespace)

            // Remove duplicate values using case-insensitive comparison.
            .Distinct(StringComparer.OrdinalIgnoreCase)

            // Maintain consistent ordering.
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)

            .ToList();
    }

    /// <summary>
    /// Normalizes social media links grouped by platform.
    ///
    /// Example input:
    /// LinkedIn:
    ///     https://linkedin.com/company/abc
    ///
    /// LINKEDIN:
    ///     https://linkedin.com/company/abc
    ///
    /// These platform names are treated as equivalent.
    ///
    /// The resulting dictionary uses case-insensitive platform keys.
    /// Duplicate URLs are removed within each platform.
    ///
    /// NOTE:
    /// This method currently performs whitespace normalization only
    /// on URLs. It does not modify URL paths, query parameters or
    /// trailing slashes because those can affect URL meaning.
    /// </summary>
    private static Dictionary<string, List<string>> NormalizeSocialLinks(
        Dictionary<string, List<string>>? socialLinks)
    {
        // Create a new dictionary with case-insensitive platform keys.
        var result = new Dictionary<string, List<string>>(
            StringComparer.OrdinalIgnoreCase);

        // Return an empty dictionary when no social links were extracted.
        if (socialLinks == null)
            return result;

        // Process each social media platform separately.
        foreach (var item in socialLinks)
        {
            // Normalize the platform name by removing unnecessary whitespace.
            var platform = NormalizeWhitespace(item.Key);

            // Ignore invalid platform names.
            if (string.IsNullOrWhiteSpace(platform))
                continue;

            // Normalize the URLs belonging to the current platform.
            var links = NormalizeTextValues(item.Value);

            // Do not store platforms without valid URLs.
            if (links.Count == 0)
                continue;

            // Check whether this platform already exists.
            // This can happen when the original dictionary uses keys
            // that differ only by casing.
            if (!result.TryGetValue(platform, out var existingLinks))
            {
                // First occurrence of this platform.
                result[platform] = links;
            }
            else
            {
                // Merge existing and newly extracted links.
                // Remove duplicate URLs after merging.
                result[platform] = existingLinks
                    .Concat(links)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
        }

        return result;
    }

    /// <summary>
    /// Standardizes whitespace inside a string.
    ///
    /// Example:
    /// "New     Delhi,   India" becomes "New Delhi, India".
    ///
    /// This method does not modify punctuation or other characters.
    /// </summary>
    private static string NormalizeWhitespace(string value)
    {
        // Trim removes whitespace from both ends.
        // Regex replaces consecutive whitespace characters with one space.
        return Regex.Replace(value.Trim(), @"\s+", " ");
    }
}
