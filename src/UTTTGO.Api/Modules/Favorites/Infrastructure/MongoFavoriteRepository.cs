using MongoDB.Bson;
using MongoDB.Driver;
using UTTTGO.Api.Modules.Favorites.Application;
using UTTTGO.Api.Shared.Infrastructure;

namespace UTTTGO.Api.Modules.Favorites.Infrastructure;

public sealed class MongoFavoriteRepository(MongoStore store) : IFavoriteRepository
{
    private IMongoCollection<FavoriteDocument> Collection =>
        store.Database.GetCollection<FavoriteDocument>("favorites");

    public async Task<FavoritePage> ListAsync(string userId, int page, int pageSize,
        CancellationToken cancellationToken)
    {
        var filter = Builders<FavoriteDocument>.Filter.Eq(favorite => favorite.UserId, userId);
        var total = await Collection.CountDocumentsAsync(filter, cancellationToken: cancellationToken);
        var skip = (int)Math.Min((long)(page - 1) * pageSize, int.MaxValue);
        var documents = await Collection.Find(filter)
            .Sort(Builders<FavoriteDocument>.Sort.Descending(favorite => favorite.CreatedAt)
                .Descending(favorite => favorite.Id))
            .Skip(skip).Limit(pageSize).ToListAsync(cancellationToken);
        return new(documents.Select(ToRecord).ToList(), total);
    }

    public async Task<FavoriteRecord> AddAsync(string userId, string productId,
        CancellationToken cancellationToken)
    {
        var filter = Builders<FavoriteDocument>.Filter.And(
            Builders<FavoriteDocument>.Filter.Eq(favorite => favorite.UserId, userId),
            Builders<FavoriteDocument>.Filter.Eq(favorite => favorite.ProductId, productId));
        FavoriteDocument? document;
        try
        {
            document = await Collection.FindOneAndUpdateAsync(filter,
                Builders<FavoriteDocument>.Update
                    .SetOnInsert(favorite => favorite.Id, ObjectId.GenerateNewId())
                    .SetOnInsert(favorite => favorite.UserId, userId)
                    .SetOnInsert(favorite => favorite.ProductId, productId)
                    .SetOnInsert(favorite => favorite.CreatedAt, DateTime.UtcNow),
                new FindOneAndUpdateOptions<FavoriteDocument>
                {
                    IsUpsert = true,
                    ReturnDocument = ReturnDocument.After
                }, cancellationToken);
        }
        catch (MongoWriteException exception) when (exception.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            document = await Collection.Find(filter).FirstOrDefaultAsync(cancellationToken);
        }
        return ToRecord(document!);
    }

    public Task RemoveAsync(string userId, string productId, CancellationToken cancellationToken) =>
        Collection.DeleteOneAsync(Builders<FavoriteDocument>.Filter.And(
            Builders<FavoriteDocument>.Filter.Eq(favorite => favorite.UserId, userId),
            Builders<FavoriteDocument>.Filter.Eq(favorite => favorite.ProductId, productId)),
            cancellationToken);

    private static FavoriteRecord ToRecord(FavoriteDocument favorite) =>
        new(favorite.Id.ToString(), favorite.UserId, favorite.ProductId, favorite.CreatedAt);
}
