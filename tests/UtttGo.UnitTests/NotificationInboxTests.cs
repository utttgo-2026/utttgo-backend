using FluentAssertions;
using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Modules.Notifications.Application;
using UTTTGO.Api.Modules.Notifications.Infrastructure;
using Xunit;

namespace UtttGo.UnitTests;

public sealed class NotificationInboxTests
{
    private static readonly DateTime Now = new(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("Accepted", "order.accepted")]
    [InlineData("InPreparation", "order.in_preparation")]
    [InlineData("Ready", "order.ready")]
    public void BuyerStatusChangesToInboxStatesAreStored(string status, string expectedType)
    {
        var entry = OrderNotificationInbox.TryCreate(Outbox(status,
            "order.status.changed:order-1:" + status), Now);

        entry.Should().NotBeNull();
        entry!.EventType.Should().Be(expectedType);
        entry.UserId.Should().Be("buyer-1");
        entry.EventId.Should().Be("order.status.changed:order-1:" + status);
        entry.OrderId.Should().Be("order-1");
        entry.OrderStatus.Should().Be(status);
        entry.CreatedAt.Should().Be(Now);
        entry.Title.Should().NotBeNullOrWhiteSpace();
        entry.Body.Should().NotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData("Pending")]
    [InlineData("Delivered")]
    [InlineData("Rejected")]
    [InlineData("CancelledByBuyer")]
    public void OtherStatusesAreNotStored(string status)
    {
        OrderNotificationInbox.TryCreate(Outbox(status, "order.status.changed:order-1:" + status), Now)
            .Should().BeNull();
    }

    [Fact]
    public void SellerSideKeysAreNotStoredForTheBuyerInbox()
    {
        var key = NotificationEventKeys.ForRecipient("order.status.changed", "order-1", "Accepted", "seller");

        OrderNotificationInbox.TryCreate(Outbox("Accepted", key), Now).Should().BeNull();
    }

    [Fact]
    public void OrderCreatedIsNeverStoredInTheBuyerInbox()
    {
        var item = Outbox("Pending", "order.created:order-1:Pending");
        item.EventType = "order.created";

        OrderNotificationInbox.TryCreate(item, Now).Should().BeNull();
    }

    [Fact]
    public void ItemsWithoutRecipientAreIgnored()
    {
        var item = Outbox("Ready", "order.status.changed:order-1:Ready");
        item.RecipientUserId = " ";

        OrderNotificationInbox.TryCreate(item, Now).Should().BeNull();
    }

    [Fact]
    public async Task UnreadCountIsScopedToTheAuthenticatedProfile()
    {
        var repository = new CountingRepository { UnreadCount = 4 };
        var service = new UnreadNotificationCountService(new ProfileDouble("Active"), repository, new AllowGate());

        var result = await service.GetAsync("valid", CancellationToken.None);

        result.Outcome.Should().Be(NotificationInboxOutcome.Success);
        result.Response!.UnreadCount.Should().Be(4);
        repository.LastUserId.Should().Be("user-1");
    }

    [Fact]
    public async Task MarkAllReadReturnsUpdatedAndRemainingCounts()
    {
        var repository = new CountingRepository { MarkAllUpdated = 3, UnreadCount = 0 };
        var service = new MarkAllNotificationsReadService(new ProfileDouble("Active"), repository, new AllowGate());

        var result = await service.MarkAllAsync("valid", CancellationToken.None);

        result.Outcome.Should().Be(NotificationInboxOutcome.Success);
        result.Response!.UpdatedCount.Should().Be(3);
        result.Response.UnreadCount.Should().Be(0);
        repository.LastUserId.Should().Be("user-1");
    }

    [Fact]
    public async Task InactiveAccountsCannotReadOrMarkTheInbox()
    {
        var repository = new CountingRepository();
        var read = await new UnreadNotificationCountService(new ProfileDouble("Suspended"), repository, new AllowGate())
            .GetAsync("valid", CancellationToken.None);
        var mark = await new MarkAllNotificationsReadService(new ProfileDouble("Suspended"), repository, new AllowGate())
            .MarkAllAsync("valid", CancellationToken.None);

        read.Outcome.Should().Be(NotificationInboxOutcome.NotActive);
        mark.Outcome.Should().Be(NotificationInboxOutcome.NotActive);
        repository.LastUserId.Should().BeNull();
    }

    [Fact]
    public async Task RateLimitedRequestsDoNotTouchTheRepository()
    {
        var repository = new CountingRepository();
        var result = await new MarkAllNotificationsReadService(new ProfileDouble("Active"), repository,
            new DenyGate()).MarkAllAsync("valid", CancellationToken.None);

        result.Outcome.Should().Be(NotificationInboxOutcome.RateLimited);
        repository.LastUserId.Should().BeNull();
    }

    private static NotificationOutboxDocument Outbox(string status, string key) => new()
    {
        EventType = "order.status.changed",
        RecipientUserId = "buyer-1",
        OrderId = "order-1",
        Status = status,
        CorrelationId = "correlation",
        IdempotencyKey = key
    };

    private sealed class ProfileDouble(string accountStatus) : IAuthenticatedLocalProfileReader
    {
        public Task<AuthenticatedLocalProfileResult> ReadAsync(string token, CancellationToken cancellationToken) =>
            Task.FromResult(new AuthenticatedLocalProfileResult(AuthenticatedLocalProfileOutcome.Success,
                new LocalLoginProfile("user-1", "subject", "user@utt.edu.mx", accountStatus, ["Buyer"])));
    }

    private sealed class AllowGate : INotificationReadRateLimitGate
    {
        public Task<bool> IsAllowedAsync(string userId, CancellationToken cancellationToken) => Task.FromResult(true);
    }

    private sealed class DenyGate : INotificationReadRateLimitGate
    {
        public Task<bool> IsAllowedAsync(string userId, CancellationToken cancellationToken) => Task.FromResult(false);
    }

    private sealed class CountingRepository : INotificationRepository
    {
        public string? LastUserId { get; private set; }
        public long UnreadCount { get; init; }
        public long MarkAllUpdated { get; init; }

        public Task<NotificationPage> ListAsync(string userId, int page, int pageSize, bool? unread,
            CancellationToken cancellationToken) => Task.FromResult(new NotificationPage([], 0));
        public Task<NotificationRecord?> MarkReadAsync(string notificationId, string userId,
            CancellationToken cancellationToken) => Task.FromResult<NotificationRecord?>(null);
        public Task<long> CountUnreadAsync(string userId, CancellationToken cancellationToken)
        {
            LastUserId = userId;
            return Task.FromResult(UnreadCount);
        }
        public Task<long> MarkAllReadAsync(string userId, CancellationToken cancellationToken)
        {
            LastUserId = userId;
            return Task.FromResult(MarkAllUpdated);
        }
    }
}
