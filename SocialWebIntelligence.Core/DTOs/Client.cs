
namespace SocialWebIntelligence.Core.Entities;

public class Client
{
    public int Id { get; set; }

    public string CompanyName { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
