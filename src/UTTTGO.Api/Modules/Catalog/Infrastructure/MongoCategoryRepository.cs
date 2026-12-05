using MongoDB.Bson;
using MongoDB.Driver;
using UTTTGO.Api.Modules.Catalog.Application;
using UTTTGO.Api.Shared.Infrastructure;

namespace UTTTGO.Api.Modules.Catalog.Infrastructure;

public sealed class MongoCategoryRepository(MongoStore store) : ICategoryRepository
{
    private IMongoCollection<CategoryDocument> Categories =>
        store.Database.GetCollection<CategoryDocument>("categories");

    public async Task<CategoryRecord?> FindByIdAsync(string categoryId, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(categoryId, out var id)) return null;
        var document = await Categories.Find(category => category.Id == id)
            .FirstOrDefaultAsync(cancellationToken);
        return document is null ? null : ToRecord(document);
    }

    public async Task<IReadOnlyList<CategoryRecord>> ListActiveAsync(CancellationToken cancellationToken)
    {
        var documents = await Categories.Find(category => category.IsActive)
            .Sort(Builders<CategoryDocument>.Sort.Ascending(category => category.SortOrder)
                .Ascending(category => category.Name))
            .ToListAsync(cancellationToken);
        return documents.Select(ToRecord).ToList();
    }

    public async Task<CategoryPage> ListAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        var filter = Builders<CategoryDocument>.Filter.Eq(category => category.IsActive, true);
        var total = await Categories.CountDocumentsAsync(filter, cancellationToken: cancellationToken);
        var skip = (int)((long)(page - 1) * pageSize);
        var documents = await Categories.Find(filter)
            .Sort(Builders<CategoryDocument>.Sort.Ascending(category => category.SortOrder)
                .Ascending(category => category.Name))
            .Skip(skip).Limit(pageSize).ToListAsync(cancellationToken);
        return new(documents.Select(ToRecord).ToList(), total);
    }

    public async Task<CategoryWriteResult> CreateAsync(string name, string normalizedName, int sortOrder,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var document = new CategoryDocument
        {
            Id = ObjectId.GenerateNewId(),
            Name = name,
            NormalizedName = normalizedName,
            SortOrder = sortOrder,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
        try { await Categories.InsertOneAsync(document, cancellationToken: cancellationToken); }
        catch (MongoWriteException ex) when (ex.WriteError?.Code == 11000) { return new(CategoryWriteOutcome.Duplicate); }
        return new(CategoryWriteOutcome.Created, ToRecord(document));
    }

    public async Task<CategoryWriteResult> UpdateAsync(string categoryId, string? name, string? normalizedName,
        int? sortOrder, bool? isActive, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(categoryId, out var id)) return new(CategoryWriteOutcome.Missing);
        var updates = new List<UpdateDefinition<CategoryDocument>> { Builders<CategoryDocument>.Update.Set(x => x.UpdatedAt, DateTime.UtcNow) };
        if (name is not null) updates.Add(Builders<CategoryDocument>.Update.Set(x => x.Name, name));
        if (normalizedName is not null) updates.Add(Builders<CategoryDocument>.Update.Set(x => x.NormalizedName, normalizedName));
        if (sortOrder is not null) updates.Add(Builders<CategoryDocument>.Update.Set(x => x.SortOrder, sortOrder.Value));
        if (isActive is not null) updates.Add(Builders<CategoryDocument>.Update.Set(x => x.IsActive, isActive.Value));
        try
        {
            var updated = await Categories.FindOneAndUpdateAsync(x => x.Id == id,
                Builders<CategoryDocument>.Update.Combine(updates),
                new FindOneAndUpdateOptions<CategoryDocument> { ReturnDocument = ReturnDocument.After }, cancellationToken);
            if (updated is null) return new(CategoryWriteOutcome.Missing);
            return new(CategoryWriteOutcome.Updated, ToRecord(updated));
        }
        catch (MongoWriteException ex) when (ex.WriteError?.Code == 11000) { return new(CategoryWriteOutcome.Duplicate); }
    }

    public async Task<CategoryDeleteResult> DeleteIfUnusedAsync(string categoryId, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(categoryId, out var id)) return new(CategoryDeleteOutcome.Missing);
        var products = store.Database.GetCollection<ProductDocument>("products");
        if (await products.Find(x => x.CategoryId == categoryId).AnyAsync(cancellationToken))
            return new(CategoryDeleteOutcome.HasProducts);
        var deleted = await Categories.DeleteOneAsync(x => x.Id == id, cancellationToken);
        return new(deleted.DeletedCount == 0 ? CategoryDeleteOutcome.Missing : CategoryDeleteOutcome.Deleted);
    }

    private static CategoryRecord ToRecord(CategoryDocument category) =>
        new(category.Id.ToString(), category.Name, category.IsActive, category.SortOrder, category.CreatedAt, category.UpdatedAt);
}
