using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace UTTTGO.Api.Modules.Favorites.Infrastructure;

public sealed class FavoriteDocument
{
    [BsonId] public ObjectId Id { get; set; }
    public string UserId { get; set; } = "";
    public string ProductId { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}
