using MongoDB.Bson;
using MongoDB.Driver;
using UTTTGO.Api.Modules.Notifications.Application;
using UTTTGO.Api.Shared.Infrastructure;

namespace UTTTGO.Api.Modules.Notifications.Infrastructure;

public sealed class MongoNotificationRepository(MongoStore store) : INotificationRepository
{
    private IMongoCollection<NotificationDocument> Collection =>
        store.Database.GetCollection<NotificationDocument>("notifications");

    public async Task<NotificationPage> ListAsync(string userId, int page, int pageSize, bool? unread,
        CancellationToken cancellationToken)
    {
        var filter = Builders<NotificationDocument>.Filter.Eq(notification => notification.UserId, userId);
        if (unread == true)
            filter &= Builders<NotificationDocument>.Filter.Eq(notification => notification.ReadAt, null);

        var total = await Collection.CountDocumentsAsync(filter, cancellationToken: cancellationToken);
        var skip = (int)Math.Min((long)(page - 1) * pageSize, int.MaxValue);
        var documents = await Collection.Find(filter)
            .Sort(Builders<NotificationDocument>.Sort.Descending(notification => notification.CreatedAt)
                .Descending(notification => notification.Id))
            .Skip(skip)
            .Limit(pageSize)
            .ToListAsync(cancellationToken);
        return new(documents.Select(ToRecord).ToList(), total);
    }

    public async Task<NotificationRecord?> MarkReadAsync(string notificationId, string userId,
        CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(notificationId, out var id)) return null;

        var ownerFilter = Builders<NotificationDocument>.Filter.And(
            Builders<NotificationDocument>.Filter.Eq(notification => notification.Id, id),
            Builders<NotificationDocument>.Filter.Eq(notification => notification.UserId, userId));
        var unreadFilter = Builders<NotificationDocument>.Filter.And(ownerFilter,
            Builders<NotificationDocument>.Filter.Eq(notification => notification.ReadAt, null));
        var updated = await Collection.FindOneAndUpdateAsync(unreadFilter,
            Builders<NotificationDocument>.Update.Set(notification => notification.ReadAt, DateTime.UtcNow),
            new FindOneAndUpdateOptions<NotificationDocument>
            {
                ReturnDocument = ReturnDocument.After
            }, cancellationToken);

        if (updated is not null) return ToRecord(updated);
        var existing = await Collection.Find(ownerFilter).FirstOrDefaultAsync(cancellationToken);
        return existing is null ? null : ToRecord(existing);
    }

    public Task<long> CountUnreadAsync(string userId, CancellationToken cancellationToken) =>
        Collection.CountDocumentsAsync(UnreadFor(userId), cancellationToken: cancellationToken);

    public async Task<long> MarkAllReadAsync(string userId, CancellationToken cancellationToken)
    {
        var result = await Collection.UpdateManyAsync(UnreadFor(userId),
            Builders<NotificationDocument>.Update.Set(notification => notification.ReadAt, DateTime.UtcNow),
            cancellationToken: cancellationToken);
        return result.ModifiedCount;
    }

    private static FilterDefinition<NotificationDocument> UnreadFor(string userId) =>
        Builders<NotificationDocument>.Filter.And(
            Builders<NotificationDocument>.Filter.Eq(notification => notification.UserId, userId),
            Builders<NotificationDocument>.Filter.Eq(notification => notification.ReadAt, null));

    private static NotificationRecord ToRecord(NotificationDocument notification) =>
        new(notification.Id.ToString(), notification.UserId, notification.EventType, notification.Title,
            notification.Body, notification.Data, notification.CreatedAt, notification.ReadAt,
            notification.EventId, notification.OrderId, notification.OrderStatus);
}
