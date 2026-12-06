using MongoDB.Bson;

namespace UTTTGO.Api.Shared.Infrastructure;

internal static class CategoryNameIndex
{
    internal const string Name = "normalizedName_unique";
    internal const string Field = "normalizedName";

    internal static bool IsPresent(IEnumerable<BsonDocument> indexes) =>
        UniqueIndexDefinition.IsPresent(indexes, Name, "normalizedName_1", new BsonDocument(Field, 1), "categories.normalizedName");
}

internal static class ChatIdempotencyIndex
{
    internal const string Name = "orderId_authorId_idempotencyKey_unique";

    internal static bool IsPresent(IEnumerable<BsonDocument> indexes) =>
        UniqueIndexDefinition.IsPresent(indexes, Name, "orderId_1_authorId_1_idempotencyKey_1",
            new BsonDocument { { "orderId", 1 }, { "authorId", 1 }, { "idempotencyKey", 1 } }, "orderMessages.idempotency");
}

internal static class UniqueIndexDefinition
{
    internal static bool IsPresent(IEnumerable<BsonDocument> indexes, string name, string legacy, BsonDocument keys, string description)
    {
        var found = false;
        foreach (var index in indexes.Where(i => i["name"] == name || i["name"] == legacy))
        {
            if (!index["key"].Equals(keys) || index.GetValue("unique", false) != true ||
                index.GetValue("sparse", false) != false || index.Contains("partialFilterExpression") ||
                (index.TryGetValue("collation", out var collation) && !collation.Equals(new BsonDocument("locale", "simple"))))
                throw new InvalidOperationException($"Incompatible {description} index: expected ascending, unique, unfiltered, simple collation.");

            found = true;
        }
        return found;
    }
}
