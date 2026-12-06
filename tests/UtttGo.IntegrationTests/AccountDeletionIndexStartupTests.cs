using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using Testcontainers.MongoDb;
using UTTTGO.Api.Modules.Identity.Infrastructure;
using UTTTGO.Api.Shared.Infrastructure;
using Xunit;

namespace UtttGo.IntegrationTests;

public sealed class AccountDeletionIndexStartupTests
{
    [Theory]
    [InlineData("legacy")]
    [InlineData("current")]
    [InlineData("fresh")]
    public async Task ConcurrentStartupsPreserveExistingQueueAndEnsureCurrentKeys(string layout)
    {
        await using var mongo = new MongoDbBuilder("mongo:7").Build();
        await mongo.StartAsync();
        var options = Options.Create(new MongoOptions { Database = "index_test", Uri = mongo.GetConnectionString() });
        var client = new MongoClient(options.Value.Uri);
        using var services = new ServiceCollection().AddSingleton<IMongoClient>(client).BuildServiceProvider();
        var store = new MongoStore(services, options);
        var collection = store.Database.GetCollection<BsonDocument>("accountDeletionOperations");
        var legacy = new BsonDocument { { "Status", 1 }, { "CreatedAt", 1 } };
        var current = new BsonDocument { { "Status", 1 }, { "UpdatedAt", 1 }, { "CreatedAt", 1 } };
        if (layout != "fresh")
            await collection.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(layout == "legacy" ? legacy : current,
                new CreateIndexOptions { Name = "recovery_queue" }));

        var startup = new AccountDeletionOperationIndexes(store, options);
        await Task.WhenAll(startup.StartAsync(default), startup.StartAsync(default));
        await startup.StartAsync(default);
        using var cursor = await collection.Indexes.ListAsync();
        var indexes = await cursor.ToListAsync();
        indexes.Single(i => i["name"] == "operation_id_unique")["unique"].AsBoolean.Should().BeTrue();
        indexes.Count(i => i["key"].Equals(current)).Should().Be(1);
        if (layout != "fresh")
            indexes.Single(i => i["name"] == "recovery_queue")["key"].Should().Be(layout == "legacy" ? legacy : current);
    }
}
