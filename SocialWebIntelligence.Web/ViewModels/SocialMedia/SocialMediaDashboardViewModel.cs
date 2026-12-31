namespace SocialWebIntelligence.Web.ViewModels.SocialMedia;

/// <summary>
/// Holds the data required by the Social Media Intelligence dashboard.
///
/// PURPOSE:
/// Keeps database entities separate from the dashboard presentation.
/// Future dashboard statistics and monitoring summaries can be added here.
/// </summary>
public class SocialMediaDashboardViewModel
{
    /// <summary>
    /// Registered social media accounts visible to the current user.
    /// </summary>
    public List<SocialMediaAccountListItemViewModel> Accounts { get; set; } = new();

    /// <summary>
    /// Number of registered accounts.
    /// </summary>
    public int TotalAccounts => Accounts.Count;

    /// <summary>
    /// Number of distinct platforms currently registered.
    /// </summary>
    public int TotalPlatforms =>
        Accounts.Select(x => x.Platform).Distinct().Count();

    /// <summary>
    /// Number of accounts currently enabled for future monitoring.
    /// </summary>
    public int ActiveAccounts => Accounts.Count(x => x.IsActive);
}

/// <summary>
/// Contains only the account information required by the dashboard.
/// Avoids exposing access tokens or other sensitive entity properties.
/// </summary>
public class SocialMediaAccountListItemViewModel
{
    public int Id { get; set; }

    public string Platform { get; set; } = string.Empty;

    public string AccountType { get; set; } = string.Empty;

    public string AccountName { get; set; } = string.Empty;

    public string ProfileUrl { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    public DateTime ConnectedAt { get; set; }
}