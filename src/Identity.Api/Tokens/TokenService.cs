using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Store.Web;

namespace Identity.Api.Tokens;

public class TokenService(SigningKey key, TimeProvider clock)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);

    public (string Token, DateTimeOffset ExpiresAt) Create(IdentityUser<Guid> user, IEnumerable<string> roles)
    {
        var now = clock.GetUtcNow();
        var expiresAt = now + Lifetime;

        // Anyone holding the token can read these claims, so nothing secret goes in here.
        // They cannot change them, because that breaks the signature.
        var claims = new List<Claim>
        {
            new("sub", user.Id.ToString()),
            new("email", user.Email!)
        };
        claims.AddRange(roles.Select(role => new Claim("role", role)));

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = StoreTokens.Issuer,
            Audience = StoreTokens.Audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = key.Credentials
        });

        return (token, expiresAt);
    }
}
