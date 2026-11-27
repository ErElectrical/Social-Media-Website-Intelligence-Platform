
using Microsoft.AspNetCore.Identity;

namespace SocialWebIntelligence.Infrastructure.Identity;

public class ApplicationUser : IdentityUser
{
    public string? DisplayName { get; set; }

    // Null for PlatformAdmin accounts.
    // Required for client employee accounts.
    public int? ClientId { get; set; }
}
