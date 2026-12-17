using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Store.Web;

public static class Tracing
{
    // Records the steps of every request and sends them to a viewer (Jaeger in Docker).
    // The address comes from OTEL_EXPORTER_OTLP_ENDPOINT. Without it, nothing is recorded.
    public static void AddStoreTracing(this WebApplicationBuilder builder, params string[] extraSources)
    {
        if (string.IsNullOrEmpty(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
        {
            return;
        }

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(builder.Environment.ApplicationName))
            .WithTracing(tracing => tracing
                .AddSource(extraSources)
                .AddAspNetCoreInstrumentation(options => options.Filter = context =>
                    // Skip the health checks, and the live connection that stays open for hours.
                    context.Request.Path != "/health" &&
                    !context.Request.Path.StartsWithSegments("/api/orders/live"))
                .AddHttpClientInstrumentation())
            .UseOtlpExporter();
    }
}
