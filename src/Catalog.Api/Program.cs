using Catalog.Api.Data;
using Catalog.Api.Messages;
using Catalog.Api.Products;
using Microsoft.EntityFrameworkCore;
using Store.Messaging;
using Store.Web;

var builder = WebApplication.CreateBuilder(args);

builder.AddStoreTracing(MessagingTracing.SourceName);

builder.Services.AddDbContext<CatalogDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("Database"),
        sql => sql.EnableRetryOnFailure()));

builder.Services.AddMessaging<CatalogDbContext>("catalog", messages => messages
    .Handle<OrderPlaced, OrderPlacedHandler>(MessageTypes.OrderPlaced)
    .Handle<OrderCancelled, OrderCancelledHandler>(MessageTypes.OrderCancelled));

builder.Services.AddValidation();      // checks [Required], [Range]... and answers 400
builder.Services.AddProblemDetails();  // every error has the same JSON shape
builder.Services.AddHealthChecks();
builder.Services.AddStoreAuthentication(builder.Configuration);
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
    await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.MigrateAsync();
}

app.MapHealthChecks("/health").AllowAnonymous();
app.MapProductEndpoints();

app.Run();

// Lets the test project start this API.
public partial class Program;
