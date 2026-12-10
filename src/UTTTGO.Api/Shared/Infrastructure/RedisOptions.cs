using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace UTTTGO.Api.Shared.Infrastructure;

public sealed class RedisOptions
{
    public string? Url { get; set; }
}

public sealed class RateLimitPolicy
{
    public int Limit { get; set; }
    public int WindowSeconds { get; set; }
}

public sealed class RateLimitingOptions
{
    public RateLimitPolicy AuthRegister { get; set; } = new();
    public RateLimitPolicy AuthLoginIp { get; set; } = new();
    public RateLimitPolicy AuthLoginEmail { get; set; } = new();
    public RateLimitPolicy AuthRefreshIp { get; set; } = new();
    public RateLimitPolicy AuthRecoveryIp { get; set; } = new();
    public RateLimitPolicy AuthRecoveryEmail { get; set; } = new();
    public RateLimitPolicy PublicSeller { get; set; } = new();
    public RateLimitPolicy AdminUsers { get; set; } = new();
    public RateLimitPolicy AdminUserStatus { get; set; } = new();
    public RateLimitPolicy Health { get; set; } = new();
    public RateLimitPolicy SellerActivation { get; set; } = new();
    public RateLimitPolicy SellerWrite { get; set; } = new();
    public RateLimitPolicy SellerMe { get; set; } = new();
    public RateLimitPolicy CatalogPublic { get; set; } = new();
    public RateLimitPolicy CatalogWrite { get; set; } = new();
    public RateLimitPolicy AiDescription { get; set; } = new();
    public RateLimitPolicy OrderCreate { get; set; } = new();
    public RateLimitPolicy OrderRead { get; set; } = new();
    public RateLimitPolicy OrderWrite { get; set; } = new();
    public RateLimitPolicy OrderCancel { get; set; } = new();
    public RateLimitPolicy OrderDeliveryToken { get; set; } = new();
    public RateLimitPolicy OrderDeliveryConfirm { get; set; } = new();
    public RateLimitPolicy MediaUpload { get; set; } = new();
    public RateLimitPolicy MediaConfirm { get; set; } = new();
    public RateLimitPolicy ReviewCreate { get; set; } = new();
    public RateLimitPolicy ReviewRead { get; set; } = new();
    public RateLimitPolicy NotificationDeviceToken { get; set; } = new();
    public RateLimitPolicy NotificationRead { get; set; } = new();
    public RateLimitPolicy FavoriteRead { get; set; } = new();
    public RateLimitPolicy FavoriteWrite { get; set; } = new();
    public RateLimitPolicy AdminCategoryWrite { get; set; } = new();
    public RateLimitPolicy AdminReviewModeration { get; set; } = new();
    public RateLimitPolicy AdminWeeklyReport { get; set; } = new();
}

public sealed class RedisRateLimiter(IServiceProvider services, IOptionsMonitor<RateLimitingOptions> options,
    IHttpContextAccessor httpContext)
{
    // Each policy is atomic; separate operations also work on Redis Cluster (no cross-slot script).
    private const string Script = """
        local count = redis.call('INCR', KEYS[1])
        if count == 1 then redis.call('EXPIRE', KEYS[1], tonumber(ARGV[2])) end
        if count > tonumber(ARGV[1]) then
            local ttl = redis.call('TTL', KEYS[1])
            return math.max(ttl, 1)
        end
        return 0
        """;

    public string ClientIp => httpContext.HttpContext?.Connection.RemoteIpAddress?.ToString()
        ?? throw new InvalidOperationException("Client IP unavailable for distributed rate limiting.");

    public async Task<bool> IsAllowedAsync(params (string Policy, string Partition)[] partitions)
    {
        if (partitions.Length == 0) throw new InvalidOperationException("Missing rate limit policy.");
        var policies = options.CurrentValue;
        long retry = 0;
        for (var i = 0; i < partitions.Length; i++)
        {
            var (policyName, partition) = partitions[i];
            var policy = policyName switch
            {
                "auth-register" => policies.AuthRegister,
                "auth-login-ip" => policies.AuthLoginIp,
                "auth-login-email" => policies.AuthLoginEmail,
                "auth-refresh-ip" => policies.AuthRefreshIp,
                "auth-recovery-ip" => policies.AuthRecoveryIp,
                "auth-recovery-email" => policies.AuthRecoveryEmail,
                "public-seller" => policies.PublicSeller,
                "admin-users" => policies.AdminUsers,
                "admin-user-status" => policies.AdminUserStatus,
                "health" => policies.Health,
                "seller-activation" => policies.SellerActivation,
                "seller-write" => policies.SellerWrite,
                "seller-me" => policies.SellerMe,
                "catalog-public" => policies.CatalogPublic,
                "catalog-write" => policies.CatalogWrite,
                "ai-description" => policies.AiDescription,
                "order-create" => policies.OrderCreate,
                "order-read" => policies.OrderRead,
                "order-write" => policies.OrderWrite,
                "order-cancel" => policies.OrderCancel,
                "order-delivery-token" => policies.OrderDeliveryToken,
                "order-delivery-confirm" => policies.OrderDeliveryConfirm,
                "media-upload" => policies.MediaUpload,
                "media-confirm" => policies.MediaConfirm,
                "review-create" => policies.ReviewCreate,
                "review-read" => policies.ReviewRead,
                "notification-device-token" => policies.NotificationDeviceToken,
                "notification-read" => policies.NotificationRead,
                "favorite-read" => policies.FavoriteRead,
                "favorite-write" => policies.FavoriteWrite,
                "admin-category-write" => policies.AdminCategoryWrite,
                "admin-review-moderation" => policies.AdminReviewModeration,
                "admin-weekly-report" => policies.AdminWeeklyReport,
                _ => throw new InvalidOperationException("Unknown rate limit policy.")
            };
            if (policy.Limit <= 0 || policy.WindowSeconds <= 0 || string.IsNullOrWhiteSpace(partition))
                throw new InvalidOperationException("Invalid rate limit configuration or partition.");
            // Never store an email or address in plaintext in a Redis key.
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(partition)));
            var key = (RedisKey)$"ratelimit:{policyName}:{hash}";
            var current = (long)await services.GetRequiredService<IConnectionMultiplexer>().GetDatabase()
                .ScriptEvaluateAsync(Script,
                [key], [policy.Limit, policy.WindowSeconds]);
            retry = Math.Max(retry, current);
        }

        if (retry <= 0) return true;
        if (httpContext.HttpContext is { } context)
            context.Response.Headers.RetryAfter = retry.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return false;
    }
}
