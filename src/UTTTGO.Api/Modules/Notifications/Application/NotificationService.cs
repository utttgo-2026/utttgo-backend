using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Modules.Notifications.Contracts;

namespace UTTTGO.Api.Modules.Notifications.Application;

public enum NotificationListOutcome { Success, Unauthorized, NotActive, RateLimited, Unavailable }
public sealed record NotificationListResult(NotificationListOutcome Outcome, NotificationListResponse? Response = null);

public sealed class ListNotificationsService(IAuthenticatedLocalProfileReader profiles,
    INotificationRepository notifications, INotificationReadRateLimitGate rateLimit) : IListNotificationsService
{
    public async Task<NotificationListResult> ListAsync(string bearer, NotificationsQuery query,
        CancellationToken cancellationToken)
    {
        try
        {
            var auth = await profiles.ReadAsync(bearer, cancellationToken);
            if (auth.Outcome is AuthenticatedLocalProfileOutcome.Unauthorized or
                AuthenticatedLocalProfileOutcome.ProfileMissing)
                return new(NotificationListOutcome.Unauthorized);
            if (auth.Outcome != AuthenticatedLocalProfileOutcome.Success || auth.Profile is null)
                return new(NotificationListOutcome.Unavailable);
            if (auth.Profile.AccountStatus != "Active") return new(NotificationListOutcome.NotActive);
            if (!await rateLimit.IsAllowedAsync(auth.Profile.Id, cancellationToken))
                return new(NotificationListOutcome.RateLimited);

            var page = await notifications.ListAsync(auth.Profile.Id, query.Page, query.PageSize,
                query.Unread, cancellationToken);
            return new(NotificationListOutcome.Success, new(
                page.Items.Select(ToResponse).ToList(), query.Page, query.PageSize, page.TotalCount));
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new(NotificationListOutcome.Unavailable);
        }
    }

    private static NotificationResponse ToResponse(NotificationRecord notification) =>
        new(notification.Id, notification.EventType, notification.Title, notification.Body,
            notification.Data, notification.CreatedAt, notification.ReadAt);
}

public interface IListNotificationsService
{
    Task<NotificationListResult> ListAsync(string bearer, NotificationsQuery query,
        CancellationToken cancellationToken);
}

public enum MarkNotificationReadOutcome { Success, Unauthorized, NotActive, NotFound, RateLimited, Unavailable }
public sealed record MarkNotificationReadResult(MarkNotificationReadOutcome Outcome,
    NotificationResponse? Response = null);

public sealed class MarkNotificationReadService(IAuthenticatedLocalProfileReader profiles,
    INotificationRepository notifications, INotificationReadRateLimitGate rateLimit)
    : IMarkNotificationReadService
{
    public async Task<MarkNotificationReadResult> MarkAsync(string bearer,
        MarkNotificationReadRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var auth = await profiles.ReadAsync(bearer, cancellationToken);
            if (auth.Outcome is AuthenticatedLocalProfileOutcome.Unauthorized or
                AuthenticatedLocalProfileOutcome.ProfileMissing)
                return new(MarkNotificationReadOutcome.Unauthorized);
            if (auth.Outcome != AuthenticatedLocalProfileOutcome.Success || auth.Profile is null)
                return new(MarkNotificationReadOutcome.Unavailable);
            if (auth.Profile.AccountStatus != "Active") return new(MarkNotificationReadOutcome.NotActive);
            if (!await rateLimit.IsAllowedAsync(auth.Profile.Id, cancellationToken))
                return new(MarkNotificationReadOutcome.RateLimited);

            var notification = await notifications.MarkReadAsync(request.NotificationId, auth.Profile.Id,
                cancellationToken);
            return notification is null
                ? new(MarkNotificationReadOutcome.NotFound)
                : new(MarkNotificationReadOutcome.Success, ToResponse(notification));
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new(MarkNotificationReadOutcome.Unavailable);
        }
    }

    private static NotificationResponse ToResponse(NotificationRecord notification) =>
        new(notification.Id, notification.EventType, notification.Title, notification.Body,
            notification.Data, notification.CreatedAt, notification.ReadAt);
}

public interface IMarkNotificationReadService
{
    Task<MarkNotificationReadResult> MarkAsync(string bearer, MarkNotificationReadRequest request,
        CancellationToken cancellationToken);
}
