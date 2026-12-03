using UTTTGO.Api.Modules.Catalog.Application;
using UTTTGO.Api.Shared.Infrastructure;

namespace UTTTGO.Api.Modules.Catalog.Infrastructure;

public sealed class RedisAdminCategoryRateLimitGate(RedisRateLimiter limiter) : IAdminCategoryRateLimitGate
{
    public Task<bool> IsAllowedAsync(string adminId, CancellationToken cancellationToken)
    { cancellationToken.ThrowIfCancellationRequested(); return limiter.IsAllowedAsync(("admin-category-write", adminId)); }
}
