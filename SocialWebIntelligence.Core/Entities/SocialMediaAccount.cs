
namespace SocialWebIntelligence.Core.Entities;

public class SocialMediaAccount
{
    public int Id { get; set; }

    public int ClientId { get; set; }

    // Facebook or Instagram
    public string Platform { get; set; } = string.Empty;

    // Page or Instagram account name
    public string AccountName { get; set; } = string.Empty;

    // Facebook Page ID or Instagram User ID
    public string PlatformAccountId { get; set; } = string.Empty;

    // Encrypted token - never store plain text
    public string AccessTokenEncrypted { get; set; } = string.Empty;

    public DateTime? TokenExpiresAt { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime ConnectedAt { get; set; } = DateTime.UtcNow;

    public DateTime? LastSyncedAt { get; set; }
}
