using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using Testcontainers.MongoDb;
using UTTTGO.Api.Modules.Notifications.Infrastructure;
using UTTTGO.Api.Shared.Infrastructure;
using Xunit;

namespace UtttGo.IntegrationTests;

public sealed class NotificationRepositoryIntegrationTests : IAsyncLifetime
{
    private readonly MongoDbContainer mongo = new MongoDbBuilder("mongo:7").Build();
    private MongoNotificationRepository repository = null!;
    private IMongoDatabase database = null!;

    public async Task InitializeAsync()
    {
        await mongo.StartAsync();
        var client = new MongoClient(mongo.GetConnectionString());
        database = client.GetDatabase("notifications_integration");
        var services = new ServiceCollection().AddSingleton<IMongoClient>(client).BuildServiceProvider();
        var store = new MongoStore(services, Options.Create(new MongoOptions
        {
            Database = "notifications_integration",
            Uri = mongo.GetConnectionString()
        }));
        repository = new MongoNotificationRepository(store);

        var collection = database.GetCollection<NotificationDocument>("notifications");
        await collection.InsertManyAsync([
            new NotificationDocument
            {
                UserId = "user-1", EventType = "order.ready", Title = "Ready", Body = "One",
                CreatedAt = DateTime.UtcNow.AddMinutes(-1)
            },
            new NotificationDocument
            {
                UserId = "user-1", EventType = "order.created", Title = "Created", Body = "Two",
                CreatedAt = DateTime.UtcNow.AddMinutes(-2)
            },
            new NotificationDocument
            {
                UserId = "user-2", EventType = "order.ready", Title = "Other", Body = "Private",
                CreatedAt = DateTime.UtcNow
            }
        ]);
    }

    public async Task DisposeAsync() => await mongo.DisposeAsync();

    [Fact]
    public async Task ListsOnlyOwnerUnreadRecordsInDescendingOrderAndMarksReadIdempotently()
    {
        var page = await repository.ListAsync("user-1", 1, 10, true, CancellationToken.None);

        page.TotalCount.Should().Be(2);
        page.Items.Should().HaveCount(2);
        page.Items.Select(item => item.Body).Should().ContainInOrder("One", "Two");

        var first = page.Items[0];
        var marked = await repository.MarkReadAsync(first.Id, "user-1", CancellationToken.None);
        var retried = await repository.MarkReadAsync(first.Id, "user-1", CancellationToken.None);

        marked!.ReadAt.Should().NotBeNull();
        retried!.ReadAt.Should().Be(marked.ReadAt);
        (await repository.MarkReadAsync(first.Id, "user-2", CancellationToken.None))
            .Should().BeNull();
    }
}
