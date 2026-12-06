using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using Testcontainers.MongoDb;
using UTTTGO.Api.Modules.Chat.Infrastructure;
using UTTTGO.Api.Shared.Infrastructure;
using Xunit;

namespace UtttGo.IntegrationTests;

public sealed class ChatMongoIndexesIntegrationTests : IAsyncLifetime
{
    private readonly MongoDbContainer mongo = new MongoDbBuilder("mongo:7").Build();
    private IMongoDatabase database = null!;
    private ChatMongoIndexes indexes = null!;

    public async Task InitializeAsync()
    {
        await mongo.StartAsync();
        var connectionString = mongo.GetConnectionString();
        var client = new MongoClient(connectionString);
        database = client.GetDatabase("chat_indexes_integration");
        var services = new ServiceCollection().AddSingleton<IMongoClient>(client).BuildServiceProvider();
        var options = Options.Create(new MongoOptions
        {
            Uri = connectionString,
            Database = "chat_indexes_integration"
        });
        var store = new MongoStore(services, options);
        indexes = new ChatMongoIndexes(store, options, NullLogger<ChatMongoIndexes>.Instance);
    }

    public async Task DisposeAsync() => await mongo.DisposeAsync();

    [Fact]
    public async Task CreatesThreeDayTtlIndexOnCreatedAt()
    {
        await this.indexes.StartAsync(default);
        var indexes = await database.GetCollection<OrderMessageDocument>("orderMessages")
            .Indexes.ListAsync();
        var ttl = (await indexes.ToListAsync()).Single(index => index["name"].AsString == "createdAt_ttl_3d");

        ttl["key"].AsBsonDocument.Names.Should().Contain("createdAt");
        ttl["key"].AsBsonDocument["createdAt"].ToInt32().Should().Be(1);
        ttl["expireAfterSeconds"].ToInt64().Should().Be(259200);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ConcurrentStartsRequireUniqueLegacyMessageKeys(bool unique)
    {
        var collection = database.GetCollection<BsonDocument>("orderMessages");
        var keys = new BsonDocument { { "orderId", 1 }, { "authorId", 1 }, { "idempotencyKey", 1 } };
        await collection.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(keys, new CreateIndexOptions { Unique = unique }));
        var starts = new[] { indexes.StartAsync(default), indexes.StartAsync(default) };
        if (unique) await Task.WhenAll(starts);
        else
        {
            foreach (var start in starts)
                (await Assert.ThrowsAsync<InvalidOperationException>(() => start)).GetBaseException().Message.Should().Contain("Incompatible orderMessages.idempotency");
        }
        using var cursor = await collection.Indexes.ListAsync();
        (await cursor.ToListAsync()).Single(i => i["key"].Equals(keys))["name"].AsString.Should().Be("orderId_1_authorId_1_idempotencyKey_1");
    }
}
