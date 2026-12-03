using Microsoft.Extensions.Options;
using MongoDB.Driver;
using UTTTGO.Api.Modules.Favorites.Application;
using UTTTGO.Api.Shared.Infrastructure;

namespace UTTTGO.Api.Modules.Favorites.Infrastructure;

public sealed class FavoriteMongoIndexes(MongoStore store, IOptions<MongoOptions> options,
    ILogger<FavoriteMongoIndexes> logger)
    : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.Value.Uri)) return;

        try
        {
            var collection = store.Database.GetCollection<FavoriteDocument>("favorites");
            var keys = Builders<FavoriteDocument>.IndexKeys;
            await collection.Indexes.CreateManyAsync([
                new CreateIndexModel<FavoriteDocument>(keys.Ascending(favorite => favorite.UserId)
                    .Ascending(favorite => favorite.ProductId),
                    new CreateIndexOptions { Unique = true, Name = "userId_productId_unique" }),
                new CreateIndexModel<FavoriteDocument>(keys.Ascending(favorite => favorite.UserId)
                    .Descending(favorite => favorite.CreatedAt).Descending(favorite => favorite.Id),
                    new CreateIndexOptions { Name = "userId_createdAt_desc" })
            ], cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogCritical(ex, "MongoDB Favorites index initialization failed.");
            throw new InvalidOperationException("MongoDB Favorites index initialization failed.", ex);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

public sealed class RedisFavoritesRateLimitGate(RedisRateLimiter limiter) : IFavoritesRateLimitGate
{
    public Task<bool> IsAllowedForReadAsync(string userId, CancellationToken cancellationToken) =>
        limiter.IsAllowedAsync(("favorite-read", userId));

    public Task<bool> IsAllowedForWriteAsync(string userId, CancellationToken cancellationToken) =>
        limiter.IsAllowedAsync(("favorite-write", userId));
}
