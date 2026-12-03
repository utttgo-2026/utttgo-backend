using UTTTGO.Api.Modules.Admin.Application;
using UTTTGO.Api.Modules.Reviews.Application;
using UTTTGO.Api.Shared.Infrastructure;

namespace UTTTGO.Api.Modules.Admin.Infrastructure;

public sealed class RedisAdminReviewModerationRateLimitGate(RedisRateLimiter limiter)
    : IAdminReviewModerationRateLimitGate
{
    public Task<bool> IsAllowedAsync(string actorId, CancellationToken cancellationToken) =>
        limiter.IsAllowedAsync(("admin-review-moderation", actorId));
}

public sealed class RedisAdminWeeklyReportRateLimitGate(RedisRateLimiter limiter)
    : IAdminWeeklyReportRateLimitGate
{
    public Task<bool> IsAllowedAsync(string actorId, CancellationToken cancellationToken) =>
        limiter.IsAllowedAsync(("admin-weekly-report", actorId));
}
