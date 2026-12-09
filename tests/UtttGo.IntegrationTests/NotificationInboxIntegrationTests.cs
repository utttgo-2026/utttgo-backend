using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using Testcontainers.MongoDb;
using UTTTGO.Api.Modules.Notifications.Application;
using UTTTGO.Api.Modules.Notifications.Infrastructure;
using UTTTGO.Api.Shared.Infrastructure;
using Xunit;

namespace UtttGo.IntegrationTests;

// Inbox persistence written by the Notifications Outbox dispatcher, against a real MongoDB.
public sealed class NotificationInboxIntegrationTests : IAsyncLifetime
{
    private readonly MongoDbContainer mongo = new MongoDbBuilder("mongo:7").Build();
    private IMongoDatabase database = null!;
    private MongoStore store = null!;

    public async Task InitializeAsync()
    {
        await mongo.StartAsync();
        var client = new MongoClient(mongo.GetConnectionString());
        database = client.GetDatabase("notifications_inbox_integration");
        var services = new ServiceCollection().AddSingleton<IMongoClient>(client).BuildServiceProvider();
        store = new MongoStore(services, Options.Create(new MongoOptions
        {
            Database = "notifications_inbox_integration",
            Uri = mongo.GetConnectionString()
        }));
    }

    public async Task DisposeAsync() => await mongo.DisposeAsync();

    [Fact]
    public async Task AcceptedIsStoredForTheBuyerEvenWithoutDeviceTokens()
    {
        await InsertOutboxAsync("buyer-a", "order-accepted", "Accepted");
        await RunDispatcherUntilOutboxSentAsync(new StubTokens(hasDevice: false), new StubSender(NotificationSendStatus.Sent));

        var entry = await FindInboxAsync("buyer-a", "order.status.changed:order-accepted:Accepted");
        entry.EventType.Should().Be("order.accepted");
        entry.OrderId.Should().Be("order-accepted");
        entry.OrderStatus.Should().Be("Accepted");
        entry.Title.Should().NotBeNullOrWhiteSpace();
        entry.Body.Should().NotBeNullOrWhiteSpace();
        entry.ReadAt.Should().BeNull();
    }

    [Fact]
    public async Task InPreparationAndReadyAreStoredEvenWhenPushFailsTransiently()
    {
        await InsertOutboxAsync("buyer-b", "order-prep", "InPreparation");
        await InsertOutboxAsync("buyer-b", "order-ready", "Ready");
        await RunDispatcherUntilInboxCountAsync("buyer-b", 2,
            new StubTokens(hasDevice: true), new StubSender(NotificationSendStatus.TransientFailure));

        (await FindInboxAsync("buyer-b", "order.status.changed:order-prep:InPreparation")).EventType
            .Should().Be("order.in_preparation");
        (await FindInboxAsync("buyer-b", "order.status.changed:order-ready:Ready")).EventType
            .Should().Be("order.ready");
    }

    [Fact]
    public async Task OtherStatusesAreNotStoredInTheInbox()
    {
        await InsertOutboxAsync("buyer-c", "order-delivered", "Delivered");
        await RunDispatcherUntilOutboxSentAsync(new StubTokens(hasDevice: false), new StubSender(NotificationSendStatus.Sent));

        (await CountInboxAsync("buyer-c")).Should().Be(0);
    }

    [Fact]
    public async Task SellerSideKeysDoNotCreateBuyerInboxEntries()
    {
        var sellerKey = NotificationEventKeys.ForRecipient("order.status.changed", "order-seller", "Accepted", "seller");
        await InsertOutboxAsync("seller-owner", "order-seller", "Accepted", sellerKey);
        await RunDispatcherUntilOutboxSentAsync(new StubTokens(hasDevice: false), new StubSender(NotificationSendStatus.Sent));

        (await CountInboxAsync("seller-owner")).Should().Be(0);
    }

    [Fact]
    public async Task ReprocessingTheSameEventDoesNotDuplicateTheEntry()
    {
        var inbox = new MongoNotificationInbox(store);
        var entry = new NotificationInboxEntry("buyer-d", "order.status.changed:order-dup:Ready", "order.ready",
            "Pedido listo", "Tu pedido está listo para recoger.", "order-dup", "Ready", "correlation",
            DateTime.UtcNow);

        await inbox.SaveAsync(entry, CancellationToken.None);
        await inbox.SaveAsync(entry, CancellationToken.None);
        await Task.WhenAll(
            inbox.SaveAsync(entry, CancellationToken.None),
            inbox.SaveAsync(entry, CancellationToken.None));

        (await CountInboxAsync("buyer-d")).Should().Be(1);
    }

    [Fact]
    public async Task RedispatchingAnOutboxItemDoesNotDuplicateTheEntry()
    {
        var outbox = await InsertOutboxAsync("buyer-e", "order-redo", "Accepted");
        var tokens = new StubTokens(hasDevice: false);
        await RunDispatcherUntilOutboxSentAsync(tokens, new StubSender(NotificationSendStatus.Sent));

        // Simulate an Outbox re-delivery of the same item.
        await database.GetCollection<NotificationOutboxDocument>("notificationOutbox").UpdateOneAsync(
            x => x.Id == outbox.Id,
            Builders<NotificationOutboxDocument>.Update.Combine(
                Builders<NotificationOutboxDocument>.Update.Set(x => x.ProcessingStatus, "Pending"),
                Builders<NotificationOutboxDocument>.Update.Set(x => x.Attempts, 0),
                Builders<NotificationOutboxDocument>.Update.Set<DateTime?>(x => x.NextAttemptAt, null)));
        await RunDispatcherUntilOutboxSentAsync(tokens, new StubSender(NotificationSendStatus.Sent));

        (await CountInboxAsync("buyer-e")).Should().Be(1);
    }

    [Fact]
    public async Task UnreadCountAndMarkAllReadOnlyAffectTheOwner()
    {
        var notifications = database.GetCollection<NotificationDocument>("notifications");
        await notifications.InsertManyAsync([
            new NotificationDocument { UserId = "owner-x", EventType = "order.ready", Title = "t", Body = "b", CreatedAt = DateTime.UtcNow },
            new NotificationDocument { UserId = "owner-x", EventType = "order.ready", Title = "t", Body = "b", CreatedAt = DateTime.UtcNow },
            new NotificationDocument { UserId = "other-y", EventType = "order.ready", Title = "t", Body = "b", CreatedAt = DateTime.UtcNow }
        ]);
        var repository = new MongoNotificationRepository(store);

        (await repository.CountUnreadAsync("owner-x", CancellationToken.None)).Should().Be(2);
        (await repository.MarkAllReadAsync("owner-x", CancellationToken.None)).Should().Be(2);
        (await repository.CountUnreadAsync("owner-x", CancellationToken.None)).Should().Be(0);
        (await repository.CountUnreadAsync("other-y", CancellationToken.None)).Should().Be(1);
    }

    private async Task<NotificationOutboxDocument> InsertOutboxAsync(string recipient, string orderId, string status,
        string? idempotencyKey = null)
    {
        var document = new NotificationOutboxDocument
        {
            Id = ObjectId.GenerateNewId(),
            EventType = "order.status.changed",
            RecipientUserId = recipient,
            OrderId = orderId,
            Status = status,
            CorrelationId = "correlation",
            IdempotencyKey = idempotencyKey ?? NotificationEventKeys.For("order.status.changed", orderId, status),
            ProcessingStatus = "Pending",
            CreatedAt = DateTime.UtcNow
        };
        await database.GetCollection<NotificationOutboxDocument>("notificationOutbox").InsertOneAsync(document);
        return document;
    }

    private async Task RunDispatcherUntilOutboxSentAsync(IDeviceTokenStore tokens, INotificationSender sender)
    {
        var outbox = database.GetCollection<NotificationOutboxDocument>("notificationOutbox");
        await RunDispatcherAsync(tokens, sender, async () =>
            await outbox.CountDocumentsAsync(x => x.ProcessingStatus != "Sent") == 0);
    }

    private async Task RunDispatcherUntilInboxCountAsync(string userId, long expected, IDeviceTokenStore tokens,
        INotificationSender sender)
    {
        await RunDispatcherAsync(tokens, sender, async () => await CountInboxAsync(userId) >= expected);
    }

    private async Task RunDispatcherAsync(IDeviceTokenStore tokens, INotificationSender sender,
        Func<Task<bool>> done)
    {
        var dispatcher = new NotificationOutboxDispatcher(store, tokens, sender,
            NullLogger<NotificationOutboxDispatcher>.Instance);
        await dispatcher.StartAsync(CancellationToken.None);
        try
        {
            var deadline = DateTime.UtcNow.AddSeconds(20);
            while (!await done())
            {
                if (DateTime.UtcNow > deadline) throw new TimeoutException("Outbox dispatch did not finish.");
                await Task.Delay(200);
            }
        }
        finally
        {
            await dispatcher.StopAsync(CancellationToken.None);
        }
    }

    private async Task<NotificationDocument> FindInboxAsync(string userId, string eventId) =>
        await database.GetCollection<NotificationDocument>("notifications")
            .Find(x => x.UserId == userId && x.EventId == eventId).SingleAsync();

    private async Task<long> CountInboxAsync(string userId) =>
        await database.GetCollection<NotificationDocument>("notifications")
            .CountDocumentsAsync(x => x.UserId == userId && x.EventId != null);

    private sealed class StubSender(NotificationSendStatus status) : INotificationSender
    {
        public Task<NotificationSendResult> SendAsync(NotificationMessage message, string token,
            CancellationToken cancellationToken) => Task.FromResult(new NotificationSendResult(status));
    }

    private sealed class StubTokens(bool hasDevice) : IDeviceTokenStore
    {
        public Task<DeviceTokenRegistration> UpsertAsync(string userId, string token, string installationId,
            string platform, string? appVersion, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> RemoveAsync(string userId, string deviceTokenId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task RemoveForUserAsync(string userId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<DeviceTokenRecord>> FindActiveAsync(string userId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<DeviceTokenRecord>>(hasDevice
                ? [new DeviceTokenRecord("device-1", userId, "protected-token", "hash")]
                : []);
        public Task DeactivateAsync(string deviceTokenId, CancellationToken cancellationToken) => Task.CompletedTask;
        public string Unprotect(string value) => "fcm-token";
    }
}
