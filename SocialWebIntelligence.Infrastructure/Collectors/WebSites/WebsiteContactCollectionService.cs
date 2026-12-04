
using HtmlAgilityPack;
using SocialWebIntelligence.Core.DTOs;
using SocialWebIntelligence.Infrastructure.Collectors.WebSites;
using System.Security.Cryptography;
using System.Text;


namespace SocialWebIntelligence.Infrastructure.Collectors.Websites;

/// <summary>
/// Discovers a Contact Us page, downloads its HTML,
/// and extracts publicly available contact information.
/// </summary>
public class WebsiteContactCollectionService
{
    private readonly IWebsiteContentProvider _contentProvider;
    private readonly WebsitePageDiscoveryService _pageDiscoveryService;
    private readonly ContactInformationExtractor _contactInformationExtractor;
    private readonly HybridWebsiteContentProvider _hybridProvider;

    public WebsiteContactCollectionService(
    IWebsiteContentProvider contentProvider,
    HybridWebsiteContentProvider hybridProvider,
    WebsitePageDiscoveryService pageDiscoveryService,
    ContactInformationExtractor contactInformationExtractor)
    {
        _contentProvider = contentProvider;
        _hybridProvider = hybridProvider;
        _pageDiscoveryService = pageDiscoveryService;
        _contactInformationExtractor = contactInformationExtractor;
    }

    public async Task<WebsiteContactCollectionResult?> CollectAsync(
        string websiteUrl,
        CancellationToken cancellationToken = default)
    {
        // Step 1: Discover the Contact Us page.
        var contactPageUrl =
            await _pageDiscoveryService.DiscoverContactPageAsync(
                websiteUrl,
                cancellationToken);

        if (string.IsNullOrWhiteSpace(contactPageUrl))
            return null;

        //// Step 2: Download the Contact Us page.
        //var pageContent = await _contentProvider.GetPageAsync(
        //    contactPageUrl,
        //    cancellationToken);

        //var html = pageContent.Html;

        //// Step 3: Extract contact information.
        //var contactInformation =
        //    _contactInformationExtractor.Extract(html);

        // Step 2: Download the Contact Us page using the normal provider.
        var pageContent = await _contentProvider.GetPageAsync(
            contactPageUrl,
            cancellationToken);

        var html = pageContent.Html;

        // Step 3: Extract contact information.
        var contactInformation =
            _contactInformationExtractor.Extract(html);

        // Step 4: If no contact information was found,
        // retry using a real browser to execute JavaScript.
        if (!HasContactInformation(contactInformation))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var renderedPage = await _hybridProvider.GetPageWithBrowserAsync(
                contactPageUrl,
                cancellationToken);

            var renderedInformation =
                _contactInformationExtractor.Extract(renderedPage.Html);

            if (HasContactInformation(renderedInformation))
            {
                pageContent = renderedPage;
                html = renderedPage.Html;
                contactInformation = renderedInformation;
            }
        }

        // Step 4: Read the page title.
        var document = new HtmlDocument();
        document.LoadHtml(html);

        var pageTitle = document.DocumentNode
            .SelectSingleNode("//title")
            ?.InnerText;

        pageTitle = pageTitle == null
            ? null
            : HtmlEntity.DeEntitize(pageTitle).Trim();

        // Step 5: Generate SHA256 hash of downloaded HTML.
        var contentBytes = Encoding.UTF8.GetBytes(html);

        var hashBytes = SHA256.HashData(contentBytes);

        var contentHash = Convert.ToHexString(hashBytes);

        // Step 6: Return extracted data and collection metadata.
        return new WebsiteContactCollectionResult
        {
            PageUrl = pageContent.FinalUrl,

            PageTitle = pageTitle,

            HttpStatusCode = pageContent.StatusCode,

            ContentHash = contentHash,

            ContactInformation = contactInformation
        };
    }

 
    private static bool HasContactInformation(ContactInformation information)
    {
        return information.Emails.Count > 0
            || information.PhoneNumbers.Count > 0
            || information.Addresses.Count > 0
            || information.SocialLinks.Values.Any(x => x.Count > 0);
    }
}
