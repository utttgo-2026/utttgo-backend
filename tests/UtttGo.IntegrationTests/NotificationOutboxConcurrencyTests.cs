using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Driver;
using UTTTGO.Api.Modules.Notifications.Application;
using UTTTGO.Api.Modules.Notifications.Infrastructure;
using UtttGo.IntegrationTests.EndToEnd;
using Xunit;

namespace UtttGo.IntegrationTests;

public sealed class NotificationOutboxConcurrencyTests
{
    [Fact]
    public async Task TwoDispatchersClaimAnEventOnlyOnce()
    {
        await using var host = await EndToEndHost.StartAsync();
        var mongo = host.Services.GetRequiredService<UTTTGO.Api.Shared.Infrastructure.MongoStore>();
        var collection = host.Database.GetCollection<NotificationOutboxDocument>("notificationOutbox");
        var eventId = ObjectId.GenerateNewId();
        await collection.InsertOneAsync(new NotificationOutboxDocument
        {
            Id = eventId,
            EventType = "order.status.changed",
            RecipientUserId = "owner-user",
            OrderId = "order-1",
            Status = "Ready",
            CorrelationId = "correlation",
            IdempotencyKey = "order.status.changed:order-1:Ready",
            ProcessingStatus = "Pending",
            CreatedAt = DateTime.UtcNow
        });

        var sender = new RecordingSender();
        var tokens = new RecordingTokens();
        var first = new NotificationOutboxDispatcher(mongo, tokens, sender,
            NullLogger<NotificationOutboxDispatcher>.Instance);
        var second = new NotificationOutboxDispatcher(mongo, tokens, sender,
            NullLogger<NotificationOutboxDispatcher>.Instance);
        await first.StartAsync(CancellationToken.None);
        await second.StartAsync(CancellationToken.None);

        await Task.Delay(TimeSpan.FromSeconds(3));
        await first.StopAsync(CancellationToken.None);
        await second.StopAsync(CancellationToken.None);

        sender.Messages.Should().Be(1);
        (await collection.Find(x => x.Id == eventId).SingleAsync()).ProcessingStatus.Should().Be("Sent");
    }

    [Fact]
    public async Task DispatcherIncludesStableEventIdInMessageData()
    {
        await using var host = await EndToEndHost.StartAsync();
        var mongo = host.Services.GetRequiredService<UTTTGO.Api.Shared.Infrastructure.MongoStore>();
        var collection = host.Database.GetCollection<NotificationOutboxDocument>("notificationOutbox");
        const string eventId = "order.status.changed:order-2:Delivered";
        await collection.InsertOneAsync(new NotificationOutboxDocument
        {
            Id = ObjectId.GenerateNewId(),
            EventType = "order.status.changed",
            RecipientUserId = "buyer-user",
            OrderId = "order-2",
            Status = "Delivered",
            CorrelationId = "correlation",
            IdempotencyKey = eventId,
            ProcessingStatus = "Pending",
            CreatedAt = DateTime.UtcNow
        });

        var sender = new RecordingSender();
        var tokens = new RecordingTokens();
        var dispatcher = new NotificationOutboxDispatcher(mongo, tokens, sender,
            NullLogger<NotificationOutboxDispatcher>.Instance);
        await dispatcher.StartAsync(CancellationToken.None);

        await Task.Delay(TimeSpan.FromSeconds(2));
        await dispatcher.StopAsync(CancellationToken.None);

        sender.Message!.Data["eventId"].Should().Be(eventId);
    }

    [Fact]
    public async Task DispatcherUsesReadyBodyWhenOnlyTheStatusIsReady()
    {
        await using var host = await EndToEndHost.StartAsync();
        var mongo = host.Services.GetRequiredService<UTTTGO.Api.Shared.Infrastructure.MongoStore>();
        var collection = host.Database.GetCollection<NotificationOutboxDocument>("notificationOutbox");
        await collection.InsertOneAsync(new NotificationOutboxDocument
        {
            Id = ObjectId.GenerateNewId(),
            EventType = "order.status.changed",
            RecipientUserId = "buyer-user",
            OrderId = "order-ready",
            Status = "Ready",
            CorrelationId = "correlation",
            IdempotencyKey = "order.status.changed:order-ready:Ready",
            ProcessingStatus = "Pending",
            CreatedAt = DateTime.UtcNow
        });

        var sender = new RecordingSender();
        var dispatcher = new NotificationOutboxDispatcher(mongo, new RecordingTokens(), sender,
            NullLogger<NotificationOutboxDispatcher>.Instance);
        await dispatcher.StartAsync(CancellationToken.None);

        await Task.Delay(TimeSpan.FromSeconds(2));
        await dispatcher.StopAsync(CancellationToken.None);

        sender.Message!.Body.Should().Be("Tu pedido está listo para recoger.");
    }

    private sealed class RecordingSender : INotificationSender
    {
        public int Messages;
        public NotificationMessage? Message;

        public Task<NotificationSendResult> SendAsync(NotificationMessage message, string token,
            CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Messages);
            Message = message;
            return Task.FromResult(new NotificationSendResult(NotificationSendStatus.Sent));
        }
    }

    private sealed class RecordingTokens : IDeviceTokenStore
    {
        private static readonly IReadOnlyList<DeviceTokenRecord> Records =
            [new("device-1", "owner-user", "protected-token", "hash")];

        public Task<DeviceTokenRegistration> UpsertAsync(string userId, string token, string installationId,
            string platform, string? appVersion, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> RemoveAsync(string userId, string deviceTokenId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task RemoveForUserAsync(string userId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<DeviceTokenRecord>> FindActiveAsync(string userId, CancellationToken cancellationToken) => Task.FromResult(Records);
        public Task DeactivateAsync(string deviceTokenId, CancellationToken cancellationToken) => Task.CompletedTask;
        public string Unprotect(string value) => "fcm-token";
    }
}
