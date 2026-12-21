using System.ComponentModel.DataAnnotations;

namespace SocialWebIntelligence.Web.ViewModels.CompetitorPrice;

/// <summary>
/// Collects the basic information required to register
/// a product from a competitor website.
/// </summary>
public class CompetitorProductCreateViewModel
{
    public int WebsiteId { get; set; }

    [Required]
    [StringLength(500)]
    [Display(Name = "Product name")]
    public string ProductName { get; set; } = string.Empty;

    [StringLength(150)]
    public string? SKU { get; set; }

    [StringLength(200)]
    public string? Brand { get; set; }

    [StringLength(200)]
    public string? Model { get; set; }

    [Required]
    [StringLength(2048)]
    [Display(Name = "Product URL")]
    public string ProductUrl { get; set; } = string.Empty;
}