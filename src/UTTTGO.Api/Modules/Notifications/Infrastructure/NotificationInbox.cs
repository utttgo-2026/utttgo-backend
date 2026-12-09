using MongoDB.Driver;
using UTTTGO.Api.Shared.Infrastructure;

namespace UTTTGO.Api.Modules.Notifications.Infrastructure;

public sealed record NotificationInboxEntry(string UserId, string EventId, string EventType, string Title,
    string Body, string OrderId, string OrderStatus, string CorrelationId, DateTime CreatedAt);

// Decides which Outbox items become in-app inbox entries. Only buyer status changes qualify:
// the seller-side keys carry a ":seller" suffix (see NotificationEventKeys.ForRecipient), and
// order.created is seller-only. Accepted, InPreparation and Ready are the inbox states.
public static class OrderNotificationInbox
{
    private const string StatusChangedEvent = "order.status.changed";
    private const string SellerKeySuffix = ":seller";

    public static NotificationInboxEntry? TryCreate(NotificationOutboxDocument item, DateTime now)
    {
        if (item.EventType != StatusChangedEvent) return null;
        if (string.IsNullOrWhiteSpace(item.RecipientUserId) || string.IsNullOrWhiteSpace(item.IdempotencyKey))
            return null;
        if (item.IdempotencyKey.EndsWith(SellerKeySuffix, StringComparison.Ordinal)) return null;

        var (type, title, body) = item.Status switch
        {
            "Accepted" => ("order.accepted", "Pedido aceptado", "Tu pedido fue aceptado por el vendedor."),
            "InPreparation" => ("order.in_preparation", "Pedido en preparación", "Tu pedido se está preparando."),
            "Ready" => ("order.ready", "Pedido listo", "Tu pedido está listo para recoger."),
            _ => (null, null, null)
        };
        if (type is null || title is null || body is null) return null;

        return new(item.RecipientUserId, item.IdempotencyKey, type, title, body, item.OrderId, item.Status,
            item.CorrelationId, now);
    }
}

// Writes inbox entries independently of FCM. The upsert is keyed by (userId, eventId), so a
// reprocessed Outbox item never creates a second entry, even under concurrent dispatchers.
public sealed class MongoNotificationInbox(MongoStore store)
{
    private IMongoCollection<NotificationDocument> Collection =>
        store.Database.GetCollection<NotificationDocument>("notifications");

    private const int DuplicateKeyCode = 11000;

    public async Task SaveAsync(NotificationInboxEntry entry, CancellationToken cancellationToken)
    {
        var filter = Builders<NotificationDocument>.Filter.And(
            Builders<NotificationDocument>.Filter.Eq(notification => notification.UserId, entry.UserId),
            Builders<NotificationDocument>.Filter.Eq(notification => notification.EventId, entry.EventId));
        var update = Builders<NotificationDocument>.Update
            .SetOnInsert(notification => notification.EventType, entry.EventType)
            .SetOnInsert(notification => notification.Title, entry.Title)
            .SetOnInsert(notification => notification.Body, entry.Body)
            .SetOnInsert(notification => notification.Data, new Dictionary<string, string>
            {
                ["eventType"] = entry.EventType,
                ["orderId"] = entry.OrderId,
                ["status"] = entry.OrderStatus,
                ["eventId"] = entry.EventId
            })
            .SetOnInsert(notification => notification.OrderId, entry.OrderId)
            .SetOnInsert(notification => notification.OrderStatus, entry.OrderStatus)
            .SetOnInsert(notification => notification.CreatedAt, entry.CreatedAt);

        try
        {
            await Collection.UpdateOneAsync(filter, update, new UpdateOptions { IsUpsert = true },
                cancellationToken);
        }
        catch (MongoWriteException exception) when (exception.WriteError?.Code == DuplicateKeyCode)
        {
            // A concurrent dispatcher already stored this entry; the outcome is the same.
        }
    }
}
