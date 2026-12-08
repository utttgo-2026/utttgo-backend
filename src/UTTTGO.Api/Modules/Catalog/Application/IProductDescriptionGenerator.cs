namespace UTTTGO.Api.Modules.Catalog.Application;

// The prompt carries only product data; the seller identity is never sent to the model.
public sealed record ProductDescriptionPrompt(string Name, IReadOnlyList<string> Ingredients,
    string? CategoryId, string Tone);

public sealed record GeneratedProductDescription(string Text, string Model);

public interface IProductDescriptionGenerator
{
    Task<GeneratedProductDescription> GenerateAsync(ProductDescriptionPrompt prompt,
        CancellationToken cancellationToken);
}

// Distributed rate limiting partitioned by the authenticated seller. It fails closed:
// a Redis failure rejects the request instead of opening the limit.
public interface IProductDescriptionRateLimitGate
{
    Task<bool> IsAllowedAsync(string sellerId, CancellationToken cancellationToken);
}
