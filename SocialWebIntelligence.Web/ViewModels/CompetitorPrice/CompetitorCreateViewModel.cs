
using System.ComponentModel.DataAnnotations;

namespace SocialWebIntelligence.Web.ViewModels.CompetitorPrice;

/// <summary>
/// Holds the information submitted when registering a competitor.
/// ClientId is intentionally excluded because it comes from the
/// authenticated user's account.
/// </summary>
public class CompetitorCreateViewModel
{
    [Required(ErrorMessage = "Competitor company name is required.")]
    [StringLength(200)]
    [Display(Name = "Competitor Company Name")]
    public string CompanyName { get; set; } = string.Empty;

    [StringLength(1000)]
    [Display(Name = "Description / Notes")]
    public string? Description { get; set; }

    [Display(Name = "Enable Monitoring")]
    public bool IsActive { get; set; } = true;

    // Used by PlatformAdmin to select the owning client.
    // ClientAdmin cannot choose another client.
    [Display(Name = "Client")]
    public int? ClientId { get; set; }
}
