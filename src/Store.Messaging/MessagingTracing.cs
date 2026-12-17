using System.Diagnostics;

namespace Store.Messaging;

// One trace follows an order through every service. Over HTTP .NET passes the trace id along
// by itself, but not through our outbox table and RabbitMQ, so we do that here.
public static class MessagingTracing
{
    public const string SourceName = "Store.Messaging";

    internal const string Header = "traceparent"; // the standard name (W3C Trace Context)

    private static readonly ActivitySource Source = new(SourceName);

    // An "activity" is .NET's word for one step in a trace. Null when nobody is tracing.
    internal static Activity? Start(string action, string type, string? messageId, ActivityKind kind, string? traceParent)
    {
        ActivityContext.TryParse(traceParent, null, isRemote: true, out var parent);
        var activity = Source.StartActivity($"{action} {type}", kind, parent);
        activity?.SetTag("messaging.system", "rabbitmq");
        activity?.SetTag("messaging.message.id", messageId);
        return activity;
    }
}
