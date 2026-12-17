using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Store.Messaging;

// OUTBOX: a message waiting to be sent. It is saved in the same transaction as the
// business data, so we never save an order without its message, or the reverse.
public class OutboxMessage
{
    public long Id { get; private set; } // also the sending order
    public Guid MessageId { get; init; } = Guid.NewGuid();
    public required string Type { get; init; }
    public required string Payload { get; init; }
    public string? TraceParent { get; init; } = Activity.Current?.Id; // see MessagingTracing
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? SentAt { get; set; }
}

// INBOX: a message we already handled. RabbitMQ may deliver the same message twice,
// and this table is how we notice.
public class ProcessedMessage
{
    public required Guid MessageId { get; init; }
    public DateTimeOffset ProcessedAt { get; init; } = DateTimeOffset.UtcNow;
}

public static class MessagingTables
{
    // Call this in OnModelCreating. Each service gets its own copy of both tables.
    public static void AddMessagingTables(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OutboxMessage>(outbox =>
        {
            outbox.ToTable("OutboxMessages");
            outbox.Property(m => m.Type).HasMaxLength(100);
            outbox.Property(m => m.TraceParent).HasMaxLength(100);
            outbox.HasIndex(m => new { m.SentAt, m.Id }); // finds unsent messages quickly
        });

        modelBuilder.Entity<ProcessedMessage>(inbox =>
        {
            inbox.ToTable("ProcessedMessages");
            inbox.HasKey(m => m.MessageId); // the database itself refuses a duplicate
            inbox.Property(m => m.MessageId).ValueGeneratedNever();
        });
    }

    // Only adds the message to the DbContext. It is stored by the next SaveChanges,
    // and OutboxPublisher sends it to RabbitMQ afterwards.
    public static void AddToOutbox<T>(this DbContext db, string type, T message) =>
        db.Add(new OutboxMessage
        {
            Type = type,
            Payload = JsonSerializer.Serialize(message, JsonSerializerOptions.Web)
        });
}
