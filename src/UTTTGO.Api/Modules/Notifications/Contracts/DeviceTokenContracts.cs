namespace UTTTGO.Api.Modules.Notifications.Contracts;

public sealed record RegisterDeviceTokenRequest(string? Token, string? InstallationId, string? Platform,
    string? AppVersion);
public sealed record DeviceTokenResponse(string DeviceTokenId, string InstallationId, string Platform,
    bool Active, DateTime UpdatedAt);

// Existing fields keep their names. EventId, OrderId, OrderStatus and IsRead were added for the inbox;
// they are null/derived for older notifications.
public sealed record NotificationResponse(string NotificationId, string EventType, string Title, string Body,
    IReadOnlyDictionary<string, string> Data, DateTime CreatedAt, DateTime? ReadAt,
    string? EventId, string? OrderId, string? OrderStatus, bool IsRead);

public sealed record NotificationListResponse(IReadOnlyList<NotificationResponse> Items, int Page,
    int PageSize, long TotalCount, long UnreadCount);

public sealed record NotificationUnreadCountResponse(long UnreadCount);

public sealed record MarkAllNotificationsReadResponse(long UpdatedCount, long UnreadCount);
