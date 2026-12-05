using UTTTGO.Api.Modules.Catalog.Contracts;
using UTTTGO.Api.Modules.Identity.Application;

namespace UTTTGO.Api.Modules.Catalog.Application;

public enum AdminCategoryOutcome { Success, Unauthorized, Forbidden, NotFound, Duplicate, HasProducts, RateLimited, Unavailable }
public sealed record AdminCategoryResult(AdminCategoryOutcome Outcome, AdminCategoryResponse? Response = null);

public interface IAdminCategoryService
{
    Task<AdminCategoryResult> CreateAsync(string token, CreateCategoryRequest request, CancellationToken cancellationToken);
    Task<AdminCategoryResult> UpdateAsync(string token, string categoryId, UpdateCategoryRequest request, CancellationToken cancellationToken);
    Task<AdminCategoryResult> DeleteAsync(string token, string categoryId, CancellationToken cancellationToken);
}

public sealed class AdminCategoryService(ISessionService session, IAdminCategoryRateLimitGate rateLimit,
    ICategoryRepository categories, ICatalogCache cache) : IAdminCategoryService
{
    public Task<AdminCategoryResult> CreateAsync(string token, CreateCategoryRequest request, CancellationToken ct) =>
        ExecuteAsync(token, ct, async profile =>
        {
            if (!await rateLimit.IsAllowedAsync(profile.Id, ct)) return new(AdminCategoryOutcome.RateLimited);
            var name = request.Name!.Trim();
            var result = await categories.CreateAsync(name, TextNormalizer.Normalize(name), request.SortOrder!.Value, ct);
            if (result.Outcome == CategoryWriteOutcome.Duplicate) return new(AdminCategoryOutcome.Duplicate);
            if (result.Category is null) return new(AdminCategoryOutcome.Unavailable);
            await cache.InvalidateAsync(ct);
            return new(AdminCategoryOutcome.Success, ToResponse(result.Category));
        });

    public Task<AdminCategoryResult> UpdateAsync(string token, string id, UpdateCategoryRequest request, CancellationToken ct) =>
        ExecuteAsync(token, ct, async profile =>
        {
            if (!await rateLimit.IsAllowedAsync(profile.Id, ct)) return new(AdminCategoryOutcome.RateLimited);
            var name = request.HasName ? request.Name!.Trim() : null;
            var result = await categories.UpdateAsync(id, name, name is null ? null : TextNormalizer.Normalize(name),
                request.HasSortOrder ? request.SortOrder : null, request.HasIsActive ? request.IsActive : null, ct);
            return result.Outcome switch
            {
                CategoryWriteOutcome.Missing => new(AdminCategoryOutcome.NotFound),
                CategoryWriteOutcome.Duplicate => new(AdminCategoryOutcome.Duplicate),
                CategoryWriteOutcome.Updated when result.Category is not null => await InvalidateAsync(result.Category, ct),
                _ => new(AdminCategoryOutcome.Unavailable)
            };
        });

    public Task<AdminCategoryResult> DeleteAsync(string token, string id, CancellationToken ct) =>
        ExecuteAsync(token, ct, async profile =>
        {
            if (!await rateLimit.IsAllowedAsync(profile.Id, ct)) return new(AdminCategoryOutcome.RateLimited);
            var result = await categories.DeleteIfUnusedAsync(id, ct);
            if (result.Outcome == CategoryDeleteOutcome.Missing) return new(AdminCategoryOutcome.NotFound);
            if (result.Outcome == CategoryDeleteOutcome.HasProducts) return new(AdminCategoryOutcome.HasProducts);
            await cache.InvalidateAsync(ct);
            return new(AdminCategoryOutcome.Success);
        });

    private async Task<AdminCategoryResult> ExecuteAsync(string token, CancellationToken ct,
        Func<LocalLoginProfile, Task<AdminCategoryResult>> operation)
    {
        try
        {
            var auth = await session.AuthenticateAsync(token, ct);
            if (auth.Outcome == SessionOutcome.Unavailable) return new(AdminCategoryOutcome.Unavailable);
            if (auth.Outcome != SessionOutcome.Success || auth.Profile is null) return new(AdminCategoryOutcome.Unauthorized);
            if (!auth.Profile.Roles.Contains("Admin", StringComparer.Ordinal)) return new(AdminCategoryOutcome.Forbidden);
            return await operation(auth.Profile);
        }
        catch (Exception) when (!ct.IsCancellationRequested) { return new(AdminCategoryOutcome.Unavailable); }
    }

    private async Task<AdminCategoryResult> InvalidateAsync(CategoryRecord category, CancellationToken ct)
    { await cache.InvalidateAsync(ct); return new(AdminCategoryOutcome.Success, ToResponse(category)); }
    private static AdminCategoryResponse ToResponse(CategoryRecord x) => new(x.CategoryId, x.Name, x.IsActive, x.SortOrder, x.CreatedAt, x.UpdatedAt);
}
