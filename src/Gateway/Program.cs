using System.Threading.RateLimiting;
using Store.Web;

var builder = WebApplication.CreateBuilder(args);

builder.AddStoreTracing();

// Which address goes to which service is in appsettings.json.
builder.Services.AddReverseProxy().LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

// Used by the /auth route: 10 tries per minute for each IP address, against password guessing.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
});
builder.Services.AddHealthChecks();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    // One page for all services. Each description is fetched through the proxy.
    app.UseSwaggerUI(options =>
    {
        foreach (var service in new[] { "identity", "catalog", "orders", "payments" })
        {
            options.SwaggerEndpoint($"/docs/{service}.json", service);
        }
    });
}

app.UseRateLimiter();
app.MapHealthChecks("/health");
app.MapReverseProxy();

// An unknown API address is an error. Without this line it would open the storefront page.
app.Map("/api/{**rest}", () => Results.NotFound());

app.Run();
