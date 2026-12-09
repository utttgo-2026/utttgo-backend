using UTTTGO.Api.Modules.Catalog.Contracts;
using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Modules.Media.Application;
using UTTTGO.Api.Shared.Moderation;

namespace UTTTGO.Api.Modules.Catalog.Application;

public interface IUpdateProductService
{
    Task<UpdateProductResult> UpdateAsync(string token, string productId, UpdateProductRequest request,
        CancellationToken cancellationToken);
}

public enum UpdateProductOutcome
{
    Updated,
    Unauthorized,
    AccountNotActive,
    NotSeller,
    NotFound,
    Conflict,
    ImageNotApproved,
    RateLimited,
    ContentRejected,
    ModerationUnavailable,
    Unavailable
}

public sealed record UpdateProductResult(UpdateProductOutcome Outcome, ProductResponse? Response = null,
    IReadOnlyList<RejectedTextField>? RejectedFields = null);

public sealed class UpdateProductService(IAuthenticatedLocalProfileReader profiles,
    ICatalogRateLimitGate rateLimit, IProductRepository products, ICategoryRepository categories,
    ITextModerationService moderation, IProductMediaAccess? media = null, ICatalogCache? cache = null)
    : IUpdateProductService
{
    public async Task<UpdateProductResult> UpdateAsync(string token, string productId,
        UpdateProductRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var authorization = await profiles.ReadAsync(token, cancellationToken);
            if (authorization.Outcome is AuthenticatedLocalProfileOutcome.Unauthorized
                or AuthenticatedLocalProfileOutcome.ProfileMissing)
                return new(UpdateProductOutcome.Unauthorized);
            if (authorization.Outcome != AuthenticatedLocalProfileOutcome.Success || authorization.Profile is null)
                return new(UpdateProductOutcome.Unavailable);

            var profile = authorization.Profile;
            if (!string.Equals(profile.AccountStatus, "Active", StringComparison.Ordinal))
                return new(UpdateProductOutcome.AccountNotActive);
            if (!profile.Roles.Contains("Seller", StringComparer.Ordinal) ||
                string.IsNullOrWhiteSpace(profile.SellerId))
                return new(UpdateProductOutcome.NotSeller);

            if (!await rateLimit.IsAllowedForWriteAsync(profile.SellerId, cancellationToken))
                return new(UpdateProductOutcome.RateLimited);

            var current = await products.FindByIdAsync(productId, cancellationToken);
            // A product of another seller is reported as missing: no existence is disclosed.
            if (current is null || current.SellerId != profile.SellerId ||
                current.Status == ProductAvailability.Deleted)
                return new(UpdateProductOutcome.NotFound);

            // Only fields present in the PATCH are evaluated; omitted fields keep their approved text.
            var moderated = await moderation.ModerateAsync(ProductModerationInputs.From(
                request.HasName ? request.Name : null,
                request.HasDescription ? request.Description : null,
                request.HasIngredients ? request.Ingredients : null), GuardrailSource.Input, cancellationToken);
            if (moderated.Outcome == TextModerationOutcome.Unavailable)
                return new(UpdateProductOutcome.ModerationUnavailable);
            if (moderated.Outcome == TextModerationOutcome.Rejected)
                return new(UpdateProductOutcome.ContentRejected, RejectedFields: moderated.RejectedFields);

            if (request.HasMediaAssetId && request.MediaAssetId is { } assetId)
            {
                if (media is null || !await media.IsApprovedForOwnerAsync(assetId, profile.Id, cancellationToken) ||
                    !await media.PromoteApprovedAsync(assetId, profile.Id, cancellationToken))
                    return new(UpdateProductOutcome.ImageNotApproved);
            }

            var changes = new ProductChanges(request.HasName, request.HasName ? request.Name!.Trim() : null,
                request.HasDescription, request.HasDescription ? request.Description!.Trim() : null,
                request.HasIngredients, request.HasIngredients
                    ? request.Ingredients!.Select(item => item.Trim()).Where(item => item.Length > 0).ToList()
                    : null,
                request.HasPrice, request.HasPrice ? request.Price : null,
                request.HasStock, request.HasStock ? request.Stock : null,
                request.HasMediaAssetId, request.MediaAssetId);

            var result = await products.UpdateOwnAsync(profile.SellerId, productId, current.Version,
                changes, cancellationToken);
            if (result.Outcome == ProductUpdateOutcome.Missing) return new(UpdateProductOutcome.NotFound);
            if (result.Outcome == ProductUpdateOutcome.Conflict) return new(UpdateProductOutcome.Conflict);

            var updated = result.Product;
            if (updated is null || updated.Version <= current.Version ||
                updated.SellerId != current.SellerId || updated.Status != current.Status ||
                updated.CategoryId != current.CategoryId ||
                updated.MediaAssetId != (request.HasMediaAssetId ? request.MediaAssetId : current.MediaAssetId))
                return new(UpdateProductOutcome.Unavailable);

            var category = await categories.FindByIdAsync(updated.CategoryId, cancellationToken);
            var image = updated.MediaAssetId is { } id && media is not null
                ? await media.GetApprovedReadUrlAsync(id, cancellationToken) : null;
            var response = ProductProjection.ToResponse(updated, null, category?.Name, null, image);
            if (cache is not null) await cache.InvalidateAsync(cancellationToken);
            return new(UpdateProductOutcome.Updated, response);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new(UpdateProductOutcome.Unavailable);
        }
    }
}
