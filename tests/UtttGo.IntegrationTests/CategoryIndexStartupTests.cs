using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using Testcontainers.MongoDb;
using UTTTGO.Api.Modules.Catalog.Infrastructure;
using UTTTGO.Api.Modules.Chat.Infrastructure;
using UTTTGO.Api.Modules.Favorites.Infrastructure;
using UTTTGO.Api.Modules.Identity.Infrastructure;
using UTTTGO.Api.Modules.Media.Infrastructure;
using UTTTGO.Api.Modules.Notifications.Infrastructure;
using UTTTGO.Api.Modules.Orders.Infrastructure;
using UTTTGO.Api.Modules.Sellers.Infrastructure;
using UTTTGO.Api.Shared.Infrastructure;
using Xunit;

namespace UtttGo.IntegrationTests;

public sealed class CategoryIndexStartupTests
{
    [Theory]
    [InlineData("fresh", true)]
    [InlineData("legacy", true)]
    [InlineData("nonunique", false)]
    [InlineData("partial", false)]
    [InlineData("sparse", false)]
    [InlineData("collation", false)]
    [InlineData("descending", false)]
    public async Task BothReplicasAndFinalVerifierEnforceTheSameDefinition(string layout, bool valid)
    {
        await using var mongo = new MongoDbBuilder("mongo:7").Build();
        await mongo.StartAsync();
        var config = Options.Create(new MongoOptions { Database = "catalog_test", Uri = mongo.GetConnectionString() });
        using var services = new ServiceCollection().AddSingleton<IMongoClient>(new MongoClient(config.Value.Uri))
            .AddSingleton(config).AddSingleton<MongoStore>().AddLogging().BuildServiceProvider();
        var collection = services.GetRequiredService<MongoStore>().Database.GetCollection<BsonDocument>("categories");
        foreach (var type in new[] { typeof(IdentityMongoIndexes), typeof(SellersMongoIndexes), typeof(FavoriteMongoIndexes),
            typeof(OrdersMongoIndexes), typeof(NotificationMongoIndexes), typeof(ChatMongoIndexes),
            typeof(AccountDeletionOperationIndexes), typeof(MediaDeletionMongoIndexes) })
            await ((IHostedService)ActivatorUtilities.CreateInstance(services, type)).StartAsync(default);

        if (layout != "fresh")
            await collection.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(
                new BsonDocument("normalizedName", layout == "descending" ? -1 : 1), new CreateIndexOptions<BsonDocument>
                {
                    Name = "normalizedName_1",
                    Unique = layout != "nonunique",
                    Sparse = layout == "sparse",
                    Collation = layout == "collation" ? new Collation("en") : null,
                    PartialFilterExpression = layout == "partial" ? new BsonDocument("active", true) : null
                }));

        var starts = Enumerable.Range(0, 2).Select(_ => ActivatorUtilities.CreateInstance<CatalogMongoIndexes>(services)
            .StartAsync(default)).ToArray();
        var verifier = ActivatorUtilities.CreateInstance<MongoIndexStartupCheck>(services);
        if (valid)
        {
            await Task.WhenAll(starts);
            await verifier.StartAsync(default);
            await collection.InsertOneAsync(new BsonDocument("normalizedName", "sample"));
            var ex = await Assert.ThrowsAsync<MongoWriteException>(() => collection.InsertOneAsync(new BsonDocument("normalizedName", "sample")));
            ex.WriteError.Category.Should().Be(ServerErrorCategory.DuplicateKey);
        }
        else
        {
            foreach (var start in starts)
                (await Assert.ThrowsAsync<InvalidOperationException>(() => start)).GetBaseException().Message.Should().Contain("Incompatible categories.normalizedName");
            (await Assert.ThrowsAsync<InvalidOperationException>(() => verifier.StartAsync(default))).Message.Should().Contain("Incompatible categories.normalizedName");
        }
        using var cursor = await collection.Indexes.ListAsync();
        (await cursor.ToListAsync()).Where(i => i["key"].AsBsonDocument.Contains("normalizedName"))
            .Select(i => i["name"].AsString).Should().Equal(layout == "fresh" ? "normalizedName_unique" : "normalizedName_1");
    }
}
