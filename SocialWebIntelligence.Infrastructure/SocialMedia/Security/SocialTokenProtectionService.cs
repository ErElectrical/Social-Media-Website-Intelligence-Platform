
using Microsoft.AspNetCore.DataProtection;

namespace SocialWebIntelligence.Infrastructure.SocialMedia.Security;

/// <summary>
/// Defines operations for protecting and retrieving social media access tokens.
/// This abstraction allows other modules to use token encryption without
/// depending directly on the ASP.NET Core Data Protection implementation.
/// </summary>
public interface ISocialTokenProtectionService
{
    /// <summary>
    /// Encrypts a plain-text access token before it is stored in the database.
    /// </summary>
    /// <param name="token">Original access token received from Meta.</param>
    /// <returns>Encrypted token that can safely be stored in the database.</returns>
    string ProtectToken(string token);

    /// <summary>
    /// Decrypts a previously protected access token when the application
    /// needs to make an authorized request to a social media API.
    /// </summary>
    /// <param name="protectedToken">Encrypted token retrieved from the database.</param>
    /// <returns>Original access token.</returns>
    string UnprotectToken(string protectedToken);
}

/// <summary>
/// Implements access-token encryption using ASP.NET Core Data Protection.
///
/// Facebook and Instagram integrations will share this service so that
/// access tokens are never stored as plain text in MariaDB.
/// </summary>
public class SocialTokenProtectionService : ISocialTokenProtectionService
{
    private readonly IDataProtector _protector;

    /// <summary>
    /// Initializes the token protection service.
    ///
    /// IDataProtectionProvider is provided by ASP.NET Core through
    /// dependency injection.
    /// </summary>
    public SocialTokenProtectionService(
        IDataProtectionProvider dataProtectionProvider)
    {
        // Create a dedicated encryption purpose for Meta access tokens.
        // The purpose string separates these tokens from other protected data.
        _protector = dataProtectionProvider.CreateProtector(
            "SocialWebIntelligence.MetaAccessTokens.v1");
    }

    /// <summary>
    /// Encrypts an access token before database storage.
    /// </summary>
    public string ProtectToken(string token)
    {
        // Reject empty tokens because they cannot represent valid credentials.
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new ArgumentException(
                "Token cannot be empty.",
                nameof(token));
        }

        // Return the protected value instead of storing the original token.
        return _protector.Protect(token);
    }

    /// <summary>
    /// Decrypts an encrypted token so it can be used for an authorized API call.
    /// </summary>
    public string UnprotectToken(string protectedToken)
    {
        // Reject empty encrypted values before attempting decryption.
        if (string.IsNullOrWhiteSpace(protectedToken))
        {
            throw new ArgumentException(
                "Protected token cannot be empty.",
                nameof(protectedToken));
        }

        // Decryption will fail if the data is invalid or the required
        // Data Protection key is unavailable.
        return _protector.Unprotect(protectedToken);
    }
}
