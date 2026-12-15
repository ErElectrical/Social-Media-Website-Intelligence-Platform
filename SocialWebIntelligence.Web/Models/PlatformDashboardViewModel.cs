
namespace SocialWebIntelligence.Web.ViewModels;

public class PlatformDashboardViewModel
{
    public int WebsiteMonitoredCompanies { get; set; }
    public int WebsiteCollections { get; set; }
    public int WebsiteDetectedChanges { get; set; }

    public int ConnectedSocialAccounts { get; set; }
    public int MonitoredSocialProfiles { get; set; }

    public int TrackedProducts { get; set; }

    public int ActiveAutomations { get; set; }

    public List<PlatformModuleOverview> Modules { get; set; } = new();
}

public class PlatformModuleOverview
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;
}
