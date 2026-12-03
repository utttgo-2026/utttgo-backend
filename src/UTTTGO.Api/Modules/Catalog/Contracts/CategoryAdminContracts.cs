using System.Text.Json;

namespace UTTTGO.Api.Modules.Catalog.Contracts;

public sealed record CreateCategoryRequest(string? Name, int? SortOrder);

public sealed record UpdateCategoryRequest(bool HasName, string? Name, bool HasSortOrder, int SortOrder,
    bool HasIsActive, bool IsActive)
{
    public static bool TryParse(JsonElement json, out UpdateCategoryRequest? request)
    {
        request = null;
        if (json.ValueKind != JsonValueKind.Object) return false;
        var hasName = false; var hasSortOrder = false; var hasIsActive = false;
        string? name = null; var sortOrder = 0; var isActive = false;
        foreach (var property in json.EnumerateObject())
        {
            switch (property.Name)
            {
                case "name" when !hasName && property.Value.ValueKind == JsonValueKind.String:
                    hasName = true; name = property.Value.GetString(); break;
                case "sortOrder" when !hasSortOrder && property.Value.TryGetInt32(out var parsed):
                    hasSortOrder = true; sortOrder = parsed; break;
                case "isActive" when !hasIsActive && property.Value.ValueKind is JsonValueKind.True or JsonValueKind.False:
                    hasIsActive = true; isActive = property.Value.GetBoolean(); break;
                default: return false;
            }
        }
        if (!hasName && !hasSortOrder && !hasIsActive) return false;
        request = new(hasName, name, hasSortOrder, sortOrder, hasIsActive, isActive);
        return true;
    }
}

public sealed record AdminCategoryResponse(string Id, string Name, bool IsActive, int SortOrder,
    DateTime CreatedAt, DateTime UpdatedAt);
