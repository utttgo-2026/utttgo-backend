using MongoDB.Bson;

namespace UTTTGO.Api.Shared.Infrastructure;

internal static class CategoryNameIndex
{
    internal const string Name = "normalizedName_unique";
    internal const string Field = "normalizedName";

    internal static bool IsPresent(IEnumerable<BsonDocument> indexes)
    {
        var found = false;
        foreach (var index in indexes.Where(i => i["name"] == Name || i["name"] == "normalizedName_1"))
        {
            if (!index["key"].Equals(new BsonDocument(Field, 1)) || index.GetValue("unique", false) != true ||
                index.GetValue("sparse", false) != false || index.Contains("partialFilterExpression") ||
                (index.TryGetValue("collation", out var collation) && !collation.Equals(new BsonDocument("locale", "simple"))))
                throw new InvalidOperationException("Incompatible categories.normalizedName index: expected ascending, unique, unfiltered, simple collation.");

            found = true;
        }
        return found;
    }
}
