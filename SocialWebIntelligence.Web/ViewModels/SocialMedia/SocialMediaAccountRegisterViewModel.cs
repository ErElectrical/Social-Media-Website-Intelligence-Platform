
using System.ComponentModel.DataAnnotations;

namespace SocialWebIntelligence.Web.ViewModels.SocialMedia;

/// <summary>
/// Holds user input for registering a social media account.
///
/// PURPOSE:
/// Keeps form validation separate from the database entity.
/// ClientId is used only for PlatformAdmin tenant selection.
/// Normal client users cannot choose their own ClientId.
/// </summary>
public class SocialMediaAccountRegisterViewModel
{
    [Required]
    [RegularExpression(
        "^(YouTube|Facebook|Instagram|Reddit|Quora)$",
        ErrorMessage = "Select a supported social media platform.")]
    public string Platform { get; set; } = "YouTube";

    [Required]
    [RegularExpression(
        "^(Own|Competitor)$",
        ErrorMessage = "Select Own Account or Competitor Account.")]
    public string AccountType { get; set; } = "Own";

    [Required]
    [StringLength(200)]
    [Display(Name = "Account / Channel Name")]
    public string AccountName { get; set; } = string.Empty;

    [Required]
    [StringLength(2048)]
    [Display(Name = "Profile / Channel URL")]
    public string ProfileUrl { get; set; } = string.Empty;

    [StringLength(500)]
    [Display(Name = "Description / Notes")]
    public string? Description { get; set; }

    // Required only when PlatformAdmin registers an account for a client.
    [Display(Name = "Client")]
    public int? ClientId { get; set; }
}
