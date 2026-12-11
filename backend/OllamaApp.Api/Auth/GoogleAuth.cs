using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using OllamaApp.Api.Options;

namespace OllamaApp.Api.Auth;

/// <summary>
/// Validates Google ID tokens (JWT) sent by the React app in "Authorization: Bearer …"
/// and restricts access to an allow-list of e-mail addresses.
/// </summary>
public static class GoogleAuth
{
    public const string AllowedUserPolicy = "AllowedUser";

    /// <summary>Owner key used for conversations when login is switched off.</summary>
    public const string LocalOwner = "local";

    private const string GoogleAuthority = "https://accounts.google.com";

    public static IServiceCollection AddGoogleAuth(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(AuthOptions.SectionName);
        services.Configure<AuthOptions>(section);
        var options = section.Get<AuthOptions>() ?? new AuthOptions();

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(jwt =>
            {
                // Signing keys are downloaded from Google's OpenID configuration.
                jwt.Authority = GoogleAuthority;
                // Keep original claim names ("email", "sub", "name") instead of long WS-* URIs.
                jwt.MapInboundClaims = false;
                jwt.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuers = [GoogleAuthority, "accounts.google.com"],
                    ValidAudience = options.GoogleClientId,
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    NameClaimType = "email",
                };
            });

        services.AddAuthorization(authz => authz.AddPolicy(AllowedUserPolicy, policy =>
        {
            if (!options.Enabled)
            {
                // Login switched off: everything is open (local development only!).
                policy.RequireAssertion(_ => true);
                return;
            }

            policy.RequireAuthenticatedUser();
            policy.RequireAssertion(ctx => IsAllowed(ctx.User, options.AllowedEmails));
        }));

        return services;
    }

    public static bool IsAllowed(ClaimsPrincipal user, IEnumerable<string> allowedEmails)
    {
        var email = user.FindFirst("email")?.Value;
        var verified = user.FindFirst("email_verified")?.Value;

        if (string.IsNullOrWhiteSpace(email)) return false;
        if (!string.Equals(verified, "true", StringComparison.OrdinalIgnoreCase)) return false;

        return allowedEmails
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Any(e => string.Equals(e.Trim(), email, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Key under which a user's conversations are stored.</summary>
    public static string OwnerOf(ClaimsPrincipal user) =>
        user.FindFirst("email")?.Value?.ToLowerInvariant() ?? LocalOwner;
}
