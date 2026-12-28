
namespace SocialWebIntelligence.Infrastructure.Collectors.Websites;

/// <summary>
/// Defines the browser-rendering provider used when static HTML
/// does not contain sufficient information for product extraction.
///
/// Keeping this dependency behind an interface allows the fallback
/// workflow to be tested without launching a real browser.
/// </summary>
public interface IPlaywrightWebsiteContentProvider
    : IWebsiteContentProvider
{
}
