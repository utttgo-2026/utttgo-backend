using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace UTTTGO.Api.Modules.Notifications.Infrastructure;

public sealed class NotificationDocument
{
    [BsonId] public ObjectId Id { get; set; }
    public string UserId { get; set; } = "";
    public string EventType { get; set; } = "";
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public Dictionary<string, string> Data { get; set; } = [];
    public DateTime CreatedAt { get; set; }
    public DateTime? ReadAt { get; set; }

    // Inbox idempotency key: the outbox IdempotencyKey of the order event. Unique per user.
    public string? EventId { get; set; }
    public string? OrderId { get; set; }
    public string? OrderStatus { get; set; }
}
