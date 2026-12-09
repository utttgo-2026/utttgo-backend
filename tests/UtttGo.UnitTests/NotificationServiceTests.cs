using FluentAssertions;
using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Modules.Notifications.Application;
using Xunit;

namespace UtttGo.UnitTests;

public sealed class NotificationServiceTests
{
    [Fact]
    public async Task ListUsesAuthenticatedUserAndReturnsPageMetadata()
    {
        var repository = new RepositoryDouble(new NotificationPage([
            Record("n-1", "user-1", DateTime.UtcNow)], 7));
        var service = new ListNotificationsService(new ProfileDouble(), repository, new RateLimitDouble());

        var result = await service.ListAsync("valid", new NotificationsQuery(2, 5, true), CancellationToken.None);

        result.Outcome.Should().Be(NotificationListOutcome.Success);
        result.Response.Should().BeEquivalentTo(new
        {
            Page = 2,
            PageSize = 5,
            TotalCount = 7L
        });
        repository.UserId.Should().Be("user-1");
        repository.Unread.Should().BeTrue();
    }

    [Fact]
    public async Task MarkReadReturnsNotFoundWhenRepositoryCannotMatchOwner()
    {
        var service = new MarkNotificationReadService(new ProfileDouble(),
            new RepositoryDouble(null), new RateLimitDouble());

        var result = await service.MarkAsync("valid",
            new MarkNotificationReadRequest("665f1d408b3f2a0012ab34ce"), CancellationToken.None);

        result.Outcome.Should().Be(MarkNotificationReadOutcome.NotFound);
    }

    [Fact]
    public async Task MarkReadKeepsTheExistingReadAtOnRetry()
    {
        var readAt = DateTime.UtcNow.AddMinutes(-1);
        var repository = new RepositoryDouble(new NotificationPage([
            Record("n-1", "user-1", DateTime.UtcNow, readAt)], 1));
        var service = new MarkNotificationReadService(new ProfileDouble(), repository, new RateLimitDouble());

        var result = await service.MarkAsync("valid",
            new MarkNotificationReadRequest("665f1d408b3f2a0012ab34ce"), CancellationToken.None);

        result.Outcome.Should().Be(MarkNotificationReadOutcome.Success);
        result.Response!.ReadAt.Should().Be(readAt);
    }

    private static NotificationRecord Record(string id, string userId, DateTime createdAt,
        DateTime? readAt = null) => new(id, userId, "order.ready", "Título", "Cuerpo",
            new Dictionary<string, string> { ["orderId"] = "order-1" }, createdAt, readAt);

    private sealed class ProfileDouble : IAuthenticatedLocalProfileReader
    {
        public Task<AuthenticatedLocalProfileResult> ReadAsync(string token, CancellationToken cancellationToken) =>
            Task.FromResult(new AuthenticatedLocalProfileResult(
                AuthenticatedLocalProfileOutcome.Success,
                new LocalLoginProfile("user-1", "subject", "user@utt.edu.mx", "Active", ["Buyer"])));
    }

    private sealed class RateLimitDouble : INotificationReadRateLimitGate
    {
        public Task<bool> IsAllowedAsync(string userId, CancellationToken cancellationToken) =>
            Task.FromResult(true);
    }

    private sealed class RepositoryDouble(NotificationPage? page) : INotificationRepository
    {
        public string? UserId { get; private set; }
        public bool? Unread { get; private set; }

        public Task<NotificationPage> ListAsync(string userId, int pageNumber, int pageSize, bool? unread,
            CancellationToken cancellationToken)
        {
            UserId = userId;
            Unread = unread;
            return Task.FromResult(page ?? new NotificationPage([], 0));
        }

        public Task<NotificationRecord?> MarkReadAsync(string notificationId, string userId,
            CancellationToken cancellationToken) => Task.FromResult(page?.Items.FirstOrDefault());

        public Task<long> CountUnreadAsync(string userId, CancellationToken cancellationToken) =>
            Task.FromResult(UnreadCount);

        public Task<long> MarkAllReadAsync(string userId, CancellationToken cancellationToken) =>
            Task.FromResult(MarkAllUpdated);

        public long UnreadCount { get; set; } = 3;
        public long MarkAllUpdated { get; set; } = 2;
    }
}
