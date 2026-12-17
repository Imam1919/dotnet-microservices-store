namespace Identity.Api.Tokens;

// The standard addresses (OpenID Connect) where other services look for the public key.
public static class PublicKeyEndpoints
{
    public static void MapPublicKeyEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/.well-known").ExcludeFromDescription();

        group.MapGet("/openid-configuration", (HttpRequest request) => Results.Json(new
        {
            issuer = Store.Web.StoreTokens.Issuer,
            jwks_uri = $"{request.Scheme}://{request.Host}/.well-known/jwks.json"
        }));

        group.MapGet("/jwks.json", (SigningKey key) => Results.Json(new
        {
            keys = new[]
            {
                new { kty = key.PublicKey.Kty, use = "sig", alg = "RS256", kid = key.PublicKey.Kid, n = key.PublicKey.N, e = key.PublicKey.E }
            }
        }));
    }
}
