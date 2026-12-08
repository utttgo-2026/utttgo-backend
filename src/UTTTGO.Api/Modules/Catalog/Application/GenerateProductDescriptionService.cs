using UTTTGO.Api.Modules.Catalog.Contracts;
using UTTTGO.Api.Modules.Identity.Application;

namespace UTTTGO.Api.Modules.Catalog.Application;

public interface IGenerateProductDescriptionService
{
    Task<GenerateProductDescriptionResult> GenerateAsync(string token, GenerateProductDescriptionRequest request,
        CancellationToken cancellationToken);
}

public enum GenerateProductDescriptionOutcome
{
    Generated,
    Unauthorized,
    AccountNotActive,
    NotSeller,
    RateLimited,
    Unavailable
}

public sealed record GenerateProductDescriptionResult(GenerateProductDescriptionOutcome Outcome,
    GenerateProductDescriptionResponse? Response = null);

public sealed class GenerateProductDescriptionService(IAuthenticatedLocalProfileReader profiles,
    IProductDescriptionRateLimitGate rateLimit, IProductDescriptionGenerator generator)
    : IGenerateProductDescriptionService
{
    public async Task<GenerateProductDescriptionResult> GenerateAsync(string token,
        GenerateProductDescriptionRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var authorization = await profiles.ReadAsync(token, cancellationToken);
            if (authorization.Outcome is AuthenticatedLocalProfileOutcome.Unauthorized
                or AuthenticatedLocalProfileOutcome.ProfileMissing)
                return new(GenerateProductDescriptionOutcome.Unauthorized);
            if (authorization.Outcome != AuthenticatedLocalProfileOutcome.Success || authorization.Profile is null)
                return new(GenerateProductDescriptionOutcome.Unavailable);

            var profile = authorization.Profile;
            if (!string.Equals(profile.AccountStatus, "Active", StringComparison.Ordinal))
                return new(GenerateProductDescriptionOutcome.AccountNotActive);
            if (!profile.Roles.Contains("Seller", StringComparer.Ordinal) ||
                string.IsNullOrWhiteSpace(profile.SellerId))
                return new(GenerateProductDescriptionOutcome.NotSeller);

            if (!await rateLimit.IsAllowedAsync(profile.SellerId, cancellationToken))
                return new(GenerateProductDescriptionOutcome.RateLimited);

            var ingredients = (request.Ingredients ?? [])
                .Select(item => item.Trim())
                .ToList();
            var tone = string.IsNullOrWhiteSpace(request.Tone)
                ? "neutral"
                : request.Tone.Trim().ToLowerInvariant();

            var generated = await generator.GenerateAsync(new ProductDescriptionPrompt(request.Name!.Trim(),
                ingredients, request.CategoryId, tone), cancellationToken);

            // Nothing is persisted: the seller edits and saves through POST/PATCH separately.
            return new(GenerateProductDescriptionOutcome.Generated,
                new GenerateProductDescriptionResponse(generated.Text, generated.Model, DateTime.UtcNow));
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Bedrock, Redis or an invalid model output never blocks manual product editing.
            return new(GenerateProductDescriptionOutcome.Unavailable);
        }
    }
}
