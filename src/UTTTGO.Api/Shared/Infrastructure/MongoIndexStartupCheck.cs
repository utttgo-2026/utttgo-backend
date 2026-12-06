using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace UTTTGO.Api.Shared.Infrastructure;

public sealed class MongoIndexStartupCheck(MongoStore store, IOptions<MongoOptions> options,
    ILogger<MongoIndexStartupCheck> logger) : IHostedService
{
    private static readonly (string Collection, string Index)[] CriticalIndexes =
    [
        ("users", "supabaseUserId_unique"),
        ("sellers", "ownerUserId_unique"),
        ("favorites", "userId_productId_unique"),
        ("categories", CategoryNameIndex.Name),
        ("orders", "buyerUserId_idempotencyKey_unique"),
        ("notificationOutbox", "idempotencyKey_unique"),
        ("orderMessages", ChatIdempotencyIndex.Name),
        ("accountDeletionOperations", "operation_id_unique"),
        ("mediaAssets", "pendingUpload_createdAt_ttl")
    ];

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.Value.Uri))
        {
            const string message = "MongoDB URI is required before starting the API.";
            logger.LogCritical("{Message}", message);
            throw new InvalidOperationException(message);
        }

        var missing = new List<string>();
        foreach (var group in CriticalIndexes.GroupBy(item => item.Collection))
        {
            var collection = store.Database.GetCollection<BsonDocument>(group.Key);
            using var cursor = await collection.Indexes.ListAsync(cancellationToken);
            var indexes = await cursor.ToListAsync(cancellationToken);
            missing.AddRange(group.Where(item => !(item.Collection switch
            {
                "categories" => CategoryNameIndex.IsPresent(indexes),
                "orderMessages" => ChatIdempotencyIndex.IsPresent(indexes),
                _ => indexes.Any(index => index["name"] == item.Index)
            }))
                .Select(item => $"{item.Collection}.{item.Index}"));
        }

        if (missing.Count > 0)
        {
            var message = "MongoDB critical indexes are missing: " + string.Join(", ", missing);
            logger.LogCritical("{Message}", message);
            throw new InvalidOperationException(message);
        }

        logger.LogInformation("MongoDB critical index check passed for {Count} indexes.", CriticalIndexes.Length);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

}
