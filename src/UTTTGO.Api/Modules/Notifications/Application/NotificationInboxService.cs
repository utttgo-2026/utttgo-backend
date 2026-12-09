using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Modules.Notifications.Contracts;

namespace UTTTGO.Api.Modules.Notifications.Application;

public enum NotificationInboxOutcome { Success, Unauthorized, NotActive, RateLimited, Unavailable }

public sealed record UnreadNotificationCountResult(NotificationInboxOutcome Outcome,
    NotificationUnreadCountResponse? Response = null);

public sealed record MarkAllNotificationsReadResult(NotificationInboxOutcome Outcome,
    MarkAllNotificationsReadResponse? Response = null);

public sealed class UnreadNotificationCountService(IAuthenticatedLocalProfileReader profiles,
    INotificationRepository notifications, INotificationReadRateLimitGate rateLimit)
    : IUnreadNotificationCountService
{
    public async Task<UnreadNotificationCountResult> GetAsync(string bearer, CancellationToken cancellationToken)
    {
        try
        {
            var gate = await InboxAccess.ResolveAsync(profiles, rateLimit, bearer, cancellationToken);
            if (gate.Outcome != NotificationInboxOutcome.Success) return new(gate.Outcome);

            var unread = await notifications.CountUnreadAsync(gate.UserId!, cancellationToken);
            return new(NotificationInboxOutcome.Success, new(unread));
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new(NotificationInboxOutcome.Unavailable);
        }
    }
}

public interface IUnreadNotificationCountService
{
    Task<UnreadNotificationCountResult> GetAsync(string bearer, CancellationToken cancellationToken);
}

public sealed class MarkAllNotificationsReadService(IAuthenticatedLocalProfileReader profiles,
    INotificationRepository notifications, INotificationReadRateLimitGate rateLimit)
    : IMarkAllNotificationsReadService
{
    public async Task<MarkAllNotificationsReadResult> MarkAllAsync(string bearer,
        CancellationToken cancellationToken)
    {
        try
        {
            var gate = await InboxAccess.ResolveAsync(profiles, rateLimit, bearer, cancellationToken);
            if (gate.Outcome != NotificationInboxOutcome.Success) return new(gate.Outcome);

            // Only documents whose userId matches the authenticated profile are updated.
            var updated = await notifications.MarkAllReadAsync(gate.UserId!, cancellationToken);
            var unread = await notifications.CountUnreadAsync(gate.UserId!, cancellationToken);
            return new(NotificationInboxOutcome.Success, new(updated, unread));
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new(NotificationInboxOutcome.Unavailable);
        }
    }
}

public interface IMarkAllNotificationsReadService
{
    Task<MarkAllNotificationsReadResult> MarkAllAsync(string bearer, CancellationToken cancellationToken);
}

internal sealed record InboxAccessResult(NotificationInboxOutcome Outcome, string? UserId);

internal static class InboxAccess
{
    // Same order as the existing list/mark services: session, account status, then rate limit (fail-closed).
    public static async Task<InboxAccessResult> ResolveAsync(IAuthenticatedLocalProfileReader profiles,
        INotificationReadRateLimitGate rateLimit, string bearer, CancellationToken cancellationToken)
    {
        var auth = await profiles.ReadAsync(bearer, cancellationToken);
        if (auth.Outcome is AuthenticatedLocalProfileOutcome.Unauthorized or
            AuthenticatedLocalProfileOutcome.ProfileMissing)
            return new(NotificationInboxOutcome.Unauthorized, null);
        if (auth.Outcome != AuthenticatedLocalProfileOutcome.Success || auth.Profile is null)
            return new(NotificationInboxOutcome.Unavailable, null);
        if (auth.Profile.AccountStatus != "Active") return new(NotificationInboxOutcome.NotActive, null);
        if (!await rateLimit.IsAllowedAsync(auth.Profile.Id, cancellationToken))
            return new(NotificationInboxOutcome.RateLimited, null);
        return new(NotificationInboxOutcome.Success, auth.Profile.Id);
    }
}
