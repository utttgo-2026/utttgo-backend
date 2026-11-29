using System.Security.Cryptography;
using System.Text;
using StackExchange.Redis;
using UTTTGO.Api.Modules.Identity.Application;

namespace UTTTGO.Api.Modules.Identity.Infrastructure;

public sealed class RedisExplicitReauthenticationStore(IServiceProvider services)
    : IExplicitReauthenticationStore
{
    private static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(15);

    public Task MarkAsync(string accessToken, long expiresIn, CancellationToken cancellationToken)
    {
        var ttl = TimeSpan.FromSeconds(Math.Min(Math.Max(expiresIn, 1), MaxAge.TotalSeconds));
        return services.GetRequiredService<IConnectionMultiplexer>().GetDatabase()
            .StringSetAsync(Key(accessToken), "1", ttl);
    }

    public Task<bool> IsRecentAsync(string accessToken, CancellationToken cancellationToken) =>
        services.GetRequiredService<IConnectionMultiplexer>().GetDatabase()
            .KeyExistsAsync(Key(accessToken));

    private static RedisKey Key(string accessToken) =>
        $"reauth:password:{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(accessToken)))}";
}
