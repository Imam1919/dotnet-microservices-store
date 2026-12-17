using Identity.Api.Accounts;
using Identity.Api.Data;
using Identity.Api.Tokens;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Store.Web;

var builder = WebApplication.CreateBuilder(args);

builder.AddStoreTracing();

builder.Services.AddDbContext<IdentityDb>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("Database"),
        sql => sql.EnableRetryOnFailure()));

builder.Services.AddAuthentication(); // SignInManager needs it
builder.Services
    .AddIdentityCore<IdentityUser<Guid>>(options =>
    {
        options.User.RequireUniqueEmail = true;

        // A long password is stronger than a short one with a forced symbol.
        options.Password.RequiredLength = 10;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;

        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddRoles<IdentityRole<Guid>>()
    .AddEntityFrameworkStores<IdentityDb>()
    .AddSignInManager();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<SigningKey>();
builder.Services.AddSingleton<TokenService>();
builder.Services.AddValidation();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
builder.Services.AddStoreOpenApi();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    // Handy while developing. In production, migrations should be a separate deploy step.
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<IdentityDb>().Database.MigrateAsync();
    await scope.ServiceProvider.SeedAdminAsync(app.Configuration);
}

app.MapHealthChecks("/health");
app.MapAccountEndpoints();
app.MapPublicKeyEndpoints();

app.Run();

// Lets the test project start this API.
public partial class Program;
