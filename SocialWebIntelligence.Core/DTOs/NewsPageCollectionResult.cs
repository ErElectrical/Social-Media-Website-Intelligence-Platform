
namespace SocialWebIntelligence.Core.DTOs;

/// <summary>
/// Contains extracted news article information along with
/// metadata describing the HTTP collection operation.
/// </summary>
public class NewsPageCollectionResult
{
    // Final article URL after HTTP redirects.
    public string PageUrl { get; set; } = string.Empty;

    // Article headline.
    public string? PageTitle { get; set; }

    // HTTP response status received from the website.
    public int HttpStatusCode { get; set; }

    // Hash of extracted article information for change detection.
    public string ContentHash { get; set; } = string.Empty;

    // Structured information extracted from the article.
    public NewsInformation NewsInformation { get; set; } = new();
}
