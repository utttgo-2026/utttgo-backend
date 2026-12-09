namespace UTTTGO.Api.Modules.Notifications.Application;

public sealed record NotificationMessage(string EventType, string RecipientUserId, string Title, string Body,
    IReadOnlyDictionary<string, string> Data, string CorrelationId, string EventId);
public enum NotificationSendStatus { Sent, Disabled, TransientFailure, Unregistered, Invalid }
public sealed record NotificationSendResult(NotificationSendStatus Status);

public interface INotificationSender
{
    Task<NotificationSendResult> SendAsync(NotificationMessage message, string token,
        CancellationToken cancellationToken);
}

public interface INotificationEventPublisher
{
    Task PublishAsync(string eventType, string recipientUserId, string orderId, string status,
        string correlationId, string idempotencyKey, CancellationToken cancellationToken);
}

public static class NotificationEventKeys
{
    public static string For(string eventType, string orderId, string status) =>
        $"{eventType}:{orderId}:{status}";

    public static string ForRecipient(string eventType, string orderId, string status, string recipientRole) =>
        $"{For(eventType, orderId, status)}:{recipientRole}";
}

public interface IDeviceTokenStore
{
    Task<DeviceTokenRegistration> UpsertAsync(string userId, string token, string installationId,
        string platform, string? appVersion, CancellationToken cancellationToken);
    Task<bool> RemoveAsync(string userId, string deviceTokenId, CancellationToken cancellationToken);
    Task RemoveForUserAsync(string userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<DeviceTokenRecord>> FindActiveAsync(string userId, CancellationToken cancellationToken);
    Task DeactivateAsync(string deviceTokenId, CancellationToken cancellationToken);
    string Unprotect(string protectedToken);
}
public sealed record DeviceTokenRegistration(string Id, string InstallationId, string Platform, bool Created,
    DateTime UpdatedAt);
public sealed record DeviceTokenRecord(string Id, string UserId, string ProtectedToken, string TokenHash);

public sealed class NotificationOptions
{
    public int DefaultPageSize { get; set; } = 20;
    public int PageSizeMax { get; set; } = 50;
}

public sealed record NotificationsQuery(int Page, int PageSize, bool? Unread);
public sealed record MarkNotificationReadRequest(string NotificationId);

// EventId, OrderId and OrderStatus are null for notifications created before the inbox existed.
public sealed record NotificationRecord(string Id, string UserId, string EventType, string Title, string Body,
    IReadOnlyDictionary<string, string> Data, DateTime CreatedAt, DateTime? ReadAt,
    string? EventId = null, string? OrderId = null, string? OrderStatus = null);

public sealed record NotificationPage(IReadOnlyList<NotificationRecord> Items, long TotalCount);

public interface INotificationRepository
{
    Task<NotificationPage> ListAsync(string userId, int page, int pageSize, bool? unread,
        CancellationToken cancellationToken);
    Task<NotificationRecord?> MarkReadAsync(string notificationId, string userId,
        CancellationToken cancellationToken);
    Task<long> CountUnreadAsync(string userId, CancellationToken cancellationToken);
    Task<long> MarkAllReadAsync(string userId, CancellationToken cancellationToken);
}

public interface INotificationReadRateLimitGate
{
    Task<bool> IsAllowedAsync(string userId, CancellationToken cancellationToken);
}
