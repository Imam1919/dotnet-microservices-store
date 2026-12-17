using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Store.Web;

// The facts Identity and the other services must agree on.
public static class StoreTokens
{
    public const string Issuer = "store-identity";
    public const string Audience = "store";
    public const string AdminRole = "admin";
    public const string AdminPolicy = "admin";
}

public static class Authentication
{
    // Checks the login token on every request. Each service does this itself, so a request
    // that somehow gets around the gateway is still refused.
    public static IServiceCollection AddStoreAuthentication(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            // Identity publishes its public key here. It is downloaded once and cached. With it
            // a service can check a token, but only Identity has the private key to create one.
            options.MetadataAddress = $"{configuration["Services:Identity"]}/.well-known/openid-configuration";
            options.RequireHttpsMetadata = false; // this call stays inside the Docker network

            options.MapInboundClaims = false; // keep the short names: sub, email, role
            options.TokenValidationParameters.ValidIssuer = StoreTokens.Issuer;
            options.TokenValidationParameters.ValidAudience = StoreTokens.Audience;
            options.TokenValidationParameters.RoleClaimType = "role";
            options.TokenValidationParameters.ClockSkew = TimeSpan.FromSeconds(30);
        });

        services.AddAuthorizationBuilder()
            // Every endpoint needs a login unless it says AllowAnonymous.
            // Forgetting a rule then blocks people, instead of letting everyone in.
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(StoreTokens.AdminPolicy, policy => policy.RequireRole(StoreTokens.AdminRole));

        return services;
    }

    public static Guid GetUserId(this ClaimsPrincipal user) =>
        Guid.Parse(user.FindFirstValue("sub") ?? throw new InvalidOperationException("The token has no sub claim."));

    public static string GetEmail(this ClaimsPrincipal user) =>
        user.FindFirstValue("email") ?? throw new InvalidOperationException("The token has no email claim.");
}
