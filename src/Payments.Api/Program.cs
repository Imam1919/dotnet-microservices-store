using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Payments.Api.Data;
using Payments.Api.Messages;
using Payments.Api.Payments;
using Store.Messaging;
using Store.Web;

var builder = WebApplication.CreateBuilder(args);

builder.AddStoreTracing(MessagingTracing.SourceName);

builder.Services.AddDbContext<PaymentsDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("Database"),
        sql => sql.EnableRetryOnFailure()));

builder.Services.AddMessaging<PaymentsDbContext>("payments", messages => messages
    .Handle<PaymentRequested, PaymentRequestedHandler>(MessageTypes.PaymentRequested));

builder.Services.AddSingleton<IPaymentGateway, FakePaymentGateway>();

builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddProblemDetails();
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
    await scope.ServiceProvider.GetRequiredService<PaymentsDbContext>().Database.MigrateAsync();
}

app.MapHealthChecks("/health").AllowAnonymous();
app.MapPaymentEndpoints();

app.Run();

// Lets the test project start this API.
public partial class Program;
