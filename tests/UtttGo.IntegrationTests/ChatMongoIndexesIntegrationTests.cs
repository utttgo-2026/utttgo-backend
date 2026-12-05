using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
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
        var indexes = new ChatMongoIndexes(store, options, NullLogger<ChatMongoIndexes>.Instance);

        await indexes.StartAsync(CancellationToken.None);
    }

    public async Task DisposeAsync() => await mongo.DisposeAsync();

    [Fact]
    public async Task CreatesThreeDayTtlIndexOnCreatedAt()
    {
        var indexes = await database.GetCollection<OrderMessageDocument>("orderMessages")
            .Indexes.ListAsync();
        var ttl = (await indexes.ToListAsync()).Single(index => index["name"].AsString == "createdAt_ttl_3d");

        ttl["key"].AsBsonDocument.Names.Should().Contain("createdAt");
        ttl["key"].AsBsonDocument["createdAt"].ToInt32().Should().Be(1);
        ttl["expireAfterSeconds"].ToInt64().Should().Be(259200);
    }
}
