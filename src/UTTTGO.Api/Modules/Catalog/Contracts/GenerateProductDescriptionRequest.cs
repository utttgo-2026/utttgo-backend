using System.Text.Json;
using System.Text.Json.Serialization;

namespace UTTTGO.Api.Modules.Catalog.Contracts;

// The seller asks for an editable description proposal. Buyer, sellerId, price,
// stock, status and version are never accepted: identity and privileged fields
// come from the authenticated local profile.
public sealed class GenerateProductDescriptionRequest
{
    public string? Name { get; init; }
    public IReadOnlyList<string>? Ingredients { get; init; }
    public string? CategoryId { get; init; }
    public string? Tone { get; init; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? UnknownFields { get; init; }
}

// The suggestion is not persisted; the client must show it in an editable field
// and save it with the existing product endpoints.
public sealed record GenerateProductDescriptionResponse(string SuggestedDescription, string Model,
    DateTime GeneratedAt);
