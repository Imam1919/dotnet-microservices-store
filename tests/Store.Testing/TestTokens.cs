using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Store.Web;

namespace Store.Testing;

// Creates login tokens for tests, signed with a test key that ApiFactory makes the API trust.
public static class TestTokens
{
    public static readonly RsaSecurityKey Key = new(RSA.Create(2048)) { KeyId = "test-key" };

    public static string Create(
        Guid userId, string? role = null, SecurityKey? key = null, DateTime? expires = null, string audience = StoreTokens.Audience)
    {
        var claims = new List<Claim> { new("sub", userId.ToString()), new("email", "customer@example.com") };
        if (role is not null) claims.Add(new Claim("role", role));

        var end = expires ?? DateTime.UtcNow.AddHours(1);
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = StoreTokens.Issuer,
            Audience = audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = end.AddHours(-1),
            NotBefore = end.AddHours(-1),
            Expires = end,
            SigningCredentials = new SigningCredentials(key ?? Key, SecurityAlgorithms.RsaSha256)
        });
    }

    public static HttpClient WithToken(this HttpClient client, string token)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}
