using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Orders.Api.Catalog;
using Orders.Api.Data;
using Orders.Api.Live;
using Orders.Api.Messages;
using Orders.Api.Orders;
using Store.Messaging;
using Store.Web;

var builder = WebApplication.CreateBuilder(args);

builder.AddStoreTracing(MessagingTracing.SourceName);

builder.Services.AddDbContext<OrdersDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("Database"),
        sql => sql.EnableRetryOnFailure()));

// A customer should not wait long when Catalog is down.
builder.Services.AddHttpClient<CatalogClient>(http =>
{
    http.BaseAddress = new Uri(builder.Configuration["Services:Catalog"]
        ?? throw new InvalidOperationException("The setting Services:Catalog is missing."));
    http.Timeout = TimeSpan.FromSeconds(5);
});

builder.Services.AddMessaging<OrdersDbContext>("orders", messages => messages
    .Handle<StockReserved, StockReservedHandler>(MessageTypes.StockReserved)
    .Handle<StockRejected, StockRejectedHandler>(MessageTypes.StockRejected)
    .Handle<PaymentSucceeded, PaymentSucceededHandler>(MessageTypes.PaymentSucceeded)
    .Handle<PaymentFailed, PaymentFailedHandler>(MessageTypes.PaymentFailed));

// Send "Pending" instead of 0.
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddValidation();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
builder.Services.AddStoreAuthentication(builder.Configuration);

builder.Services.AddSignalR();
builder.Services.AddSingleton<IUserIdProvider, UserIdProvider>();
builder.Services.AddScoped<OrderNotifier>();

// Browsers cannot add a header to a WebSocket, so SignalR sends the token in the address.
// Accept that only for the live connection.
builder.Services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            if (context.HttpContext.Request.Path.StartsWithSegments(OrdersHub.Path))
            {
                context.Token = context.Request.Query["access_token"];
            }
            return Task.CompletedTask;
        }
    });

builder.Services.AddStoreOpenApi();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous(); // shown on the gateway's Swagger page

    // Handy while developing. In production, migrations should be a separate deploy step.
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<OrdersDbContext>().Database.MigrateAsync();
}

app.MapHealthChecks("/health").AllowAnonymous();
app.MapOrderEndpoints();
app.MapHub<OrdersHub>(OrdersHub.Path).RequireAuthorization();

app.Run();

// Lets the test project start this API.
public partial class Program;
