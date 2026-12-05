namespace UTTTGO.Api.Modules.Notifications.Contracts;

public sealed record RegisterDeviceTokenRequest(string? Token, string? InstallationId, string? Platform,
    string? AppVersion);
public sealed record DeviceTokenResponse(string DeviceTokenId, string InstallationId, string Platform,
    bool Active, DateTime UpdatedAt);

public sealed record NotificationResponse(string NotificationId, string EventType, string Title, string Body,
    IReadOnlyDictionary<string, string> Data, DateTime CreatedAt, DateTime? ReadAt);

public sealed record NotificationListResponse(IReadOnlyList<NotificationResponse> Items, int Page,
    int PageSize, long TotalCount);
