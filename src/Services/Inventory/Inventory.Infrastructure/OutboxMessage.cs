using System.Text.Json;

namespace CommercePlatform.Inventory.Infrastructure;

public sealed class OutboxMessage
{
    private OutboxMessage()
    {
    }

    public Guid Id { get; private set; }
    public string EventType { get; private set; } = "";
    public string Payload { get; private set; } = "";
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? PublishedAt { get; private set; }

    public static OutboxMessage Create<T>(string eventType, T integrationEvent) =>
        new()
        {
            Id = Guid.NewGuid(),
            EventType = eventType,
            Payload = JsonSerializer.Serialize(integrationEvent),
            CreatedAt = DateTimeOffset.UtcNow
        };

    public void MarkPublished() => PublishedAt = DateTimeOffset.UtcNow;
}
