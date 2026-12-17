using System.ComponentModel.DataAnnotations;
using Identity.Api.Tokens;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;

namespace Identity.Api.Accounts;

// The upper limit matters: hashing a huge password would keep the server busy.
public record RegisterRequest(
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(100)] string Password);

public record LoginRequest(
    [Required, StringLength(256)] string Email,
    [Required, StringLength(100)] string Password);

public record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt, string Email, IList<string> Roles);

public static class AccountEndpoints
{
    public static void MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Accounts");

        group.MapPost("/register", Register);
        group.MapPost("/login", Login);
    }

    private static async Task<Results<Created, ValidationProblem>> Register(
        RegisterRequest request, UserManager<IdentityUser<Guid>> users)
    {
        var user = new IdentityUser<Guid> { UserName = request.Email, Email = request.Email };
        var result = await users.CreateAsync(user, request.Password); // stores a hash, never the password
        if (result.Succeeded)
        {
            return TypedResults.Created();
        }

        // The user name is the email here, so skip the second message about the same problem.
        return TypedResults.ValidationProblem(result.Errors
            .Where(e => e.Code != nameof(IdentityErrorDescriber.DuplicateUserName))
            .GroupBy(e => e.Code.Contains("Password") ? "password" : "email")
            .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray()));
    }

    private static async Task<Results<Ok<LoginResponse>, ProblemHttpResult>> Login(
        LoginRequest request,
        UserManager<IdentityUser<Guid>> users,
        SignInManager<IdentityUser<Guid>> signIn,
        TokenService tokens)
    {
        var user = await users.FindByEmailAsync(request.Email);

        // lockoutOnFailure: after 5 wrong passwords the account is locked for 5 minutes.
        if (user is null ||
            !(await signIn.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true)).Succeeded)
        {
            // One message for every case, so it does not tell which part was wrong.
            return TypedResults.Problem(
                "Wrong email or password, or too many attempts. Please try again later.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var roles = await users.GetRolesAsync(user);
        var (token, expiresAt) = tokens.Create(user, roles);
        return TypedResults.Ok(new LoginResponse(token, expiresAt, user.Email!, roles));
    }
}
