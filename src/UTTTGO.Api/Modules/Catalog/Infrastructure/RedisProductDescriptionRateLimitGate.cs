using UTTTGO.Api.Modules.Catalog.Application;
using UTTTGO.Api.Shared.Infrastructure;

namespace UTTTGO.Api.Modules.Catalog.Infrastructure;

public sealed class RedisProductDescriptionRateLimitGate(RedisRateLimiter limiter)
    : IProductDescriptionRateLimitGate
{
    public Task<bool> IsAllowedAsync(string sellerId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return limiter.IsAllowedAsync(("ai-description", sellerId));
    }
}
