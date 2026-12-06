using Microsoft.Extensions.Options;
using MongoDB.Driver;
using UTTTGO.Api.Shared.Infrastructure;

namespace UTTTGO.Api.Modules.Catalog.Infrastructure;

public sealed class CatalogMongoIndexes(MongoStore store, IOptions<MongoOptions> options,
    ILogger<CatalogMongoIndexes> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.Value.Uri)) return;
        try
        {
            var database = store.Database;
            var products = database.GetCollection<ProductDocument>("products");
            var categories = database.GetCollection<CategoryDocument>("categories");
            var productKeys = Builders<ProductDocument>.IndexKeys;
            var categoryKeys = Builders<CategoryDocument>.IndexKeys;

            await products.Indexes.CreateManyAsync(
            [
                new CreateIndexModel<ProductDocument>(productKeys.Ascending(product => product.Status)
                    .Descending(product => product.CreatedAt).Ascending(product => product.Id),
                    new CreateIndexOptions<ProductDocument> { Name = "status_createdAt_desc" }),
                new CreateIndexModel<ProductDocument>(productKeys.Ascending(product => product.SellerId)
                    .Ascending(product => product.Status),
                    new CreateIndexOptions<ProductDocument> { Name = "sellerId_status" }),
                new CreateIndexModel<ProductDocument>(productKeys.Ascending(product => product.CategoryId)
                    .Ascending(product => product.Status),
                    new CreateIndexOptions<ProductDocument> { Name = "categoryId_status" }),
                new CreateIndexModel<ProductDocument>(productKeys.Ascending(product => product.Price)
                    .Ascending(product => product.Status),
                    new CreateIndexOptions<ProductDocument> { Name = "price_status" }),
                new CreateIndexModel<ProductDocument>(productKeys.Ascending(product => product.Status)
                    .Ascending(product => product.NormalizedName).Ascending(product => product.Id),
                    new CreateIndexOptions<ProductDocument> { Name = "status_normalizedName_asc" })
            ], cancellationToken);

            await categories.Indexes.CreateOneAsync(
                new CreateIndexModel<CategoryDocument>(categoryKeys.Ascending(category => category.IsActive)
                    .Ascending(category => category.SortOrder).Ascending(category => category.Name),
                    new CreateIndexOptions<CategoryDocument> { Name = "isActive_sortOrder_name" }), cancellationToken: cancellationToken);
            using var cursor = await categories.Indexes.ListAsync(cancellationToken);
            if (!CategoryNameIndex.IsPresent(await cursor.ToListAsync(cancellationToken)))
                await categories.Indexes.CreateOneAsync(new CreateIndexModel<CategoryDocument>(
                    categoryKeys.Ascending(category => category.NormalizedName),
                    new CreateIndexOptions { Name = CategoryNameIndex.Name, Unique = true, Collation = Collation.Simple }),
                    cancellationToken: cancellationToken);
        }
        catch (MongoException ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Raw server messages (e.g. duplicate keys) may contain document values.
            logger.LogCritical("MongoDB Catalog index initialization failed ({ErrorType}).", ex.GetType().Name);
            throw new InvalidOperationException("MongoDB Catalog index initialization failed.");
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogCritical(ex, "MongoDB Catalog index initialization failed.");
            throw new InvalidOperationException("MongoDB Catalog index initialization failed.", ex);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
