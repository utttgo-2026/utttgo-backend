using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Shared.Infrastructure;

namespace UTTTGO.Api.Modules.Identity.Infrastructure;

// Distributed (Redis) and fail-closed: a limiter exception propagates and the service answers 503.
public sealed class RedisPasswordRecoveryRateLimitGate(RedisRateLimiter limiter) : IPasswordRecoveryRateLimitGate
{
    public Task<bool> IsAllowedAsync(string? email, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ip = limiter.ClientIp;
        return email is null
            ? limiter.IsAllowedAsync(("auth-recovery-ip", ip))
            : limiter.IsAllowedAsync(("auth-recovery-ip", ip), ("auth-recovery-email", email));
    }
}
