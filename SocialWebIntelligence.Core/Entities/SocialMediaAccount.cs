
namespace SocialWebIntelligence.Core.Entities;

/// <summary>
/// Represents a social media account or public profile registered
/// by a client for monitoring and intelligence purposes.
///
/// PLATFORM EXTENSION POINT:
/// New platforms can be added through the registration validation
/// and their own collectors without changing this shared entity.
/// </summary>
public class SocialMediaAccount
{
    public int Id { get; set; }

    // Tenant ownership. Every account must belong to a client.
    public int ClientId { get; set; }

    // Platform name: YouTube, Facebook, Instagram, Reddit or Quora.
    public string Platform { get; set; } = string.Empty;

    // Own or Competitor.
    public string AccountType { get; set; } = string.Empty;

    // Display name of the channel, page, profile or account.
    public string AccountName { get; set; } = string.Empty;

    // Public URL used to identify and access the registered profile.
    public string ProfileUrl { get; set; } = string.Empty;

    // Optional platform-specific ID.
    // It can be populated later when a platform collector identifies it.
    public string? PlatformAccountId { get; set; }

    // Encrypted OAuth token.
    // Null is allowed for public competitor profiles and accounts
    // that have not completed platform authorization.
    public string? AccessTokenEncrypted { get; set; }

    public DateTime? TokenExpiresAt { get; set; }

    // Optional notes supplied during registration.
    public string? Description { get; set; }

    // Registration does not automatically mean data collection has started.
    public bool IsActive { get; set; } = true;

    // Records when the account was registered.
    public DateTime ConnectedAt { get; set; } = DateTime.UtcNow;

    // Updated by a future platform-specific synchronization service.
    public DateTime? LastSyncedAt { get; set; }
}
