using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;

namespace SocialWebIntelligence.Infrastructure.Identity;

public static class IdentitySeeder
{
    public static async Task SeedRolesAsync(
        RoleManager<IdentityRole> roleManager)
    {
        string[] roles =
        [
            "PlatformAdmin",
            "ClientAdmin",
            "ClientViewer"
        ];

        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                var result = await roleManager.CreateAsync(
                    new IdentityRole(role));

                if (!result.Succeeded)
                {
                    var errors = string.Join(
                        ", ",
                        result.Errors.Select(x => x.Description));

                    throw new InvalidOperationException(
                        $"Failed to create role '{role}': {errors}");
                }
            }
        }
    }

    public static async Task SeedPlatformAdminAsync(
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    IConfiguration configuration)
    {
        // Do not create another admin if one already exists.
        var admins = await userManager.GetUsersInRoleAsync("PlatformAdmin");

        if (admins.Count > 0)
            return;

        var email = configuration["BootstrapAdmin:Email"];
        var password = configuration["BootstrapAdmin:Password"];
        var displayName = configuration["BootstrapAdmin:DisplayName"];

        if (string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "Bootstrap admin credentials are not configured.");
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            DisplayName = displayName ?? "Platform Administrator",
            ClientId = null,
            EmailConfirmed = true
        };

        var createResult = await userManager.CreateAsync(user, password);

        if (!createResult.Succeeded)
        {
            var errors = string.Join(
                ", ",
                createResult.Errors.Select(x => x.Description));

            throw new InvalidOperationException(
                $"Failed to create PlatformAdmin: {errors}");
        }

        var roleResult = await userManager.AddToRoleAsync(
            user, "PlatformAdmin");

        if (!roleResult.Succeeded)
        {
            var errors = string.Join(
                ", ",
                roleResult.Errors.Select(x => x.Description));

            throw new InvalidOperationException(
                $"Failed to assign PlatformAdmin role: {errors}");
        }
    }
}