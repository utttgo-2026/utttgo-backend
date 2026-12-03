using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using Testcontainers.MongoDb;
using UTTTGO.Api.Modules.Favorites.Infrastructure;
using UTTTGO.Api.Shared.Infrastructure;
using Xunit;

namespace UtttGo.IntegrationTests;

public sealed class FavoriteRepositoryIntegrationTests : IAsyncLifetime
{
    private readonly MongoDbContainer mongo = new MongoDbBuilder("mongo:7").Build();
    private MongoFavoriteRepository repository = null!;
    private IMongoDatabase database = null!;

    public async Task InitializeAsync()
    {
        await mongo.StartAsync();
        var connectionString = mongo.GetConnectionString();
        var client = new MongoClient(connectionString);
        database = client.GetDatabase("favorites_integration");
        var services = new ServiceCollection().AddSingleton<IMongoClient>(client).BuildServiceProvider();
        var store = new MongoStore(services, Options.Create(new MongoOptions
        {
            Uri = connectionString,
            Database = "favorites_integration"
        }));
        var indexes = new FavoriteMongoIndexes(store, Options.Create(new MongoOptions
        {
            Uri = connectionString,
            Database = "favorites_integration"
        }), NullLogger<FavoriteMongoIndexes>.Instance);
        await indexes.StartAsync(CancellationToken.None);
        repository = new MongoFavoriteRepository(store);
    }

    public async Task DisposeAsync() => await mongo.DisposeAsync();

    [Fact]
    public async Task UpsertIsUniqueAndDeleteIsScopedToUser()
    {
        var first = await repository.AddAsync("user-1", "665f1d408b3f2a0012ab34ce", CancellationToken.None);
        var repeated = await repository.AddAsync("user-1", "665f1d408b3f2a0012ab34ce", CancellationToken.None);
        await repository.AddAsync("user-2", "665f1d408b3f2a0012ab34ce", CancellationToken.None);

        repeated.Id.Should().Be(first.Id);
        (await repository.ListAsync("user-1", 1, 20, CancellationToken.None)).TotalCount.Should().Be(1);
        (await repository.ListAsync("user-2", 1, 20, CancellationToken.None)).TotalCount.Should().Be(1);

        await repository.RemoveAsync("user-1", "665f1d408b3f2a0012ab34ce", CancellationToken.None);
        (await repository.ListAsync("user-1", 1, 20, CancellationToken.None)).TotalCount.Should().Be(0);
        (await repository.ListAsync("user-2", 1, 20, CancellationToken.None)).TotalCount.Should().Be(1);

        var indexes = await database.GetCollection<FavoriteDocument>("favorites").Indexes.ListAsync();
        (await indexes.ToListAsync()).Select(index => index["name"].AsString)
            .Should().Contain("userId_productId_unique");
    }
}
