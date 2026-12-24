
using System.ComponentModel.DataAnnotations;

namespace SocialWebIntelligence.Web.ViewModels.CompetitorPrice;

/// <summary>
/// Holds website details submitted when registering
/// a competitor website.
/// </summary>
public class CompetitorWebsiteCreateViewModel
{
    public int CompetitorId { get; set; }

    [Required(ErrorMessage = "Website name is required.")]
    [StringLength(200)]
    [Display(Name = "Website Name")]
    public string WebsiteName { get; set; } = string.Empty;

    // The controller validates that this is an absolute HTTP/HTTPS URL.
    // Avoid [Url] because local development URLs must also be supported.
    [Required(ErrorMessage = "Website URL is required.")]
    [StringLength(2048)]
    [Display(Name = "Website URL")]
    public string Url { get; set; } = string.Empty;

    [Display(Name = "Enable Monitoring")]
    public bool IsActive { get; set; } = true;
}
