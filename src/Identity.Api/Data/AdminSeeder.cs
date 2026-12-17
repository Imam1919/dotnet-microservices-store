using Microsoft.AspNetCore.Identity;
using Store.Web;

namespace Identity.Api.Data;

// Creates the first admin from the settings. Nobody can become an admin through the API.
public static class AdminSeeder
{
    public static async Task SeedAdminAsync(this IServiceProvider services, IConfiguration configuration)
    {
        var email = configuration["Admin:Email"];
        var password = configuration["Admin:Password"];
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
        {
            return;
        }

        var roles = services.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        if (!await roles.RoleExistsAsync(StoreTokens.AdminRole))
        {
            Check(await roles.CreateAsync(new IdentityRole<Guid>(StoreTokens.AdminRole)));
        }

        var users = services.GetRequiredService<UserManager<IdentityUser<Guid>>>();
        if (await users.FindByEmailAsync(email) is null)
        {
            var admin = new IdentityUser<Guid> { UserName = email, Email = email };
            Check(await users.CreateAsync(admin, password));
            Check(await users.AddToRoleAsync(admin, StoreTokens.AdminRole));
        }
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                "Could not create the admin: " + string.Join(" ", result.Errors.Select(e => e.Description)));
        }
    }
}
