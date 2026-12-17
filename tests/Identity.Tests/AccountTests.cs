using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Identity.Api.Accounts;
using Identity.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Store.Testing;
using Store.Web;

namespace Identity.Tests;

public class IdentityApiFactory : ApiFactory<Program, IdentityDb>
{
    public const string AdminEmail = "admin@example.com";
    public const string AdminPassword = "admin-password-for-tests";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Admin:Email", AdminEmail);
        builder.UseSetting("Admin:Password", AdminPassword);
    }
}

public sealed class AccountTests : IDisposable
{
    private const string Email = "sara@example.com";
    private const string Password = "a long enough password";

    private readonly IdentityApiFactory _factory = new();
    private readonly HttpClient _client;

    public AccountTests() => _client = _factory.CreateClient();

    public void Dispose() => _factory.Dispose();

    private Task<HttpResponseMessage> Register(string email = Email, string password = Password) =>
        _client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, password));

    private Task<HttpResponseMessage> Login(string email = Email, string password = Password) =>
        _client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));

    [Fact]
    public async Task New_customer_gets_a_token_that_other_services_can_check()
    {
        Assert.Equal(HttpStatusCode.Created, (await Register()).StatusCode);
        var login = await (await Login()).Content.ReadFromJsonAsync<LoginResponse>();

        // Check it the way Orders does: with only the published public key.
        var keys = new JsonWebKeySet(await _client.GetStringAsync("/.well-known/jwks.json"));
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(login!.AccessToken, new TokenValidationParameters
        {
            ValidIssuer = StoreTokens.Issuer,
            ValidAudience = StoreTokens.Audience,
            IssuerSigningKeys = keys.GetSigningKeys()
        });

        Assert.True(result.IsValid);
        Assert.Equal(Email, result.Claims["email"]);
        Assert.False(result.Claims.ContainsKey("role")); // a new account is never an admin
    }

    [Fact]
    public async Task Published_key_contains_no_private_parts()
    {
        var json = JsonDocument.Parse(await _client.GetStringAsync("/.well-known/jwks.json"));

        var names = json.RootElement.GetProperty("keys")[0].EnumerateObject().Select(p => p.Name).Order();
        Assert.Equal(["alg", "e", "kid", "kty", "n", "use"], names);
    }

    [Fact]
    public async Task Admin_from_the_settings_has_the_admin_role()
    {
        // The API does this itself at startup, but only in the Development environment.
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.SeedAdminAsync(scope.ServiceProvider.GetRequiredService<IConfiguration>());
        }

        var login = await (await Login(IdentityApiFactory.AdminEmail, IdentityApiFactory.AdminPassword))
            .Content.ReadFromJsonAsync<LoginResponse>();

        Assert.Equal([StoreTokens.AdminRole], login!.Roles);
    }

    [Theory]
    [InlineData("not-an-email", Password)]
    [InlineData(Email, "short")]
    public async Task Invalid_registration_is_rejected(string email, string password)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Register(email, password)).StatusCode);
    }

    [Fact]
    public async Task Same_email_cannot_register_twice()
    {
        await Register();

        Assert.Equal(HttpStatusCode.BadRequest, (await Register(Email.ToUpperInvariant())).StatusCode);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_get_the_same_answer()
    {
        await Register();

        var wrongPassword = await Login(password: "wrong password");
        var unknownEmail = await Login(email: "nobody@example.com");

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        Assert.Equal(await ReadDetail(wrongPassword), await ReadDetail(unknownEmail));

        static async Task<string?> ReadDetail(HttpResponseMessage response) =>
            (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString();
    }

    [Fact]
    public async Task Account_is_locked_after_five_wrong_passwords()
    {
        await Register();
        for (var i = 0; i < 5; i++)
        {
            await Login(password: "wrong password");
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await Login()).StatusCode); // even the right one
    }
}
