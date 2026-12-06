using StackExchange.Redis;
using UTTTGO.Api.Modules.Identity.Application;

namespace UTTTGO.Api.Modules.Identity.Infrastructure;

public sealed class RedisActiveSessionRegistry(IServiceProvider services) : IActiveSessionRegistry
{
    private IDatabase Database => services.GetRequiredService<IConnectionMultiplexer>().GetDatabase();
    // Redis is the clock and serialization point for both replicas. Keep the
    // generation prefix compatible with the JWT gate; legacy entries cannot rotate.
    private const string Write = """
        local now = tonumber(redis.call('TIME')[1])
        local old = redis.call('GET', KEYS[1])
        local absolute = now + 30*86400
        if ARGV[6] ~= '' then
          if old ~= ARGV[6] then return 0 end
          absolute = tonumber(string.match(old, '^[^|]+|%d+|[^|]+|(%d+)|'))
        end
        local untilAt = math.min(absolute, now + 7*86400)
        if untilAt <= now or tonumber(ARGV[2]) <= now then return 0 end
        if old then
          local gen,exp,hash = string.match(old,'^([^|]+)|(%d+)|([^|]*)')
          if gen == ARGV[1] then return 0 end
          if gen and tonumber(exp)>now then redis.call('SET','revoked:'..gen,'1','EXAT',exp) end
          if hash and hash ~= '' then
            if ARGV[6] == '' then redis.call('SET','session:refresh:'..hash,'!','EX',7*86400)
            else redis.call('DEL','session:refresh:'..hash) end
          end
          if gen then redis.call('HDEL',KEYS[2],gen) end
        end
        redis.call('SET',KEYS[1],ARGV[1]..'|'..ARGV[2]..'|'..ARGV[3]..'|'..absolute..'|'..ARGV[5],'EXAT',untilAt)
        redis.call('SET','session:refresh:'..ARGV[3],ARGV[4],'EXAT',untilAt)
        redis.call('HSET',KEYS[2],ARGV[1],ARGV[2]); redis.call('EXPIREAT',KEYS[2],untilAt)
        return 1
        """;

    public async Task<SessionReplacement> ReplaceAsync(string subject, string generation, long expiresAtUnix, string refreshToken,
        CancellationToken ct, string? family = null)
    {
        if (!await Publish(subject, generation, expiresAtUnix, SessionToken.HashRefreshToken(refreshToken), family ?? generation, "", ct))
            throw new ExternalDependencyUnavailableException();
        return new(null);
    }

    public async Task<RefreshReservation> ReserveAsync(string hash, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        const string script = """
            local sub = redis.call('GET',KEYS[1]); if not sub then return {} end
            if sub=='!' then return {'!'} end
            local key='session:current:'..sub; local old=redis.call('GET',key)
            if not old then return {} end
            local gen,exp,h,abs,family=string.match(old,'^([^|]+)|(%d+)|([^|]+)|(%d+)|([^|]+)$')
            if h~=ARGV[1] then return {} end
            local reserved=gen..'|'..exp..'|'..ARGV[2]..'|'..abs..'|'..family
            redis.call('DEL',KEYS[1]); redis.call('SET',key,reserved,'KEEPTTL')
            return {sub,reserved,family}
            """;
        var result = (RedisResult[])(await Database.ScriptEvaluateAsync(script,
            [(RedisKey)$"session:refresh:{hash}"], [hash, Guid.NewGuid().ToString("N")]))!;
        return result.Length switch
        {
            3 => new(RefreshSessionValidation.Current, result[0].ToString(), result[1].ToString(), result[2].ToString()),
            1 => new(RefreshSessionValidation.Replaced),
            _ => new(RefreshSessionValidation.Invalid)
        };
    }

    public Task<bool> RotateAsync(RefreshReservation r, string generation, long expiry, string hash, CancellationToken ct) =>
        Publish(r.Subject, generation, expiry, hash, r.Family, r.Expected, ct);

    public async Task AbandonAsync(RefreshReservation r)
    {
        const string script = "if redis.call('GET',KEYS[1])==ARGV[1] then redis.call('DEL',KEYS[1]) end";
        await Database.ScriptEvaluateAsync(script, [(RedisKey)$"session:current:{r.Subject}"], [r.Expected]);
    }

    private async Task<bool> Publish(string subject, string generation, long expiry, string hash, string family, string expected, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (generation.Contains('|') || family.Contains('|')) throw new ExternalDependencyUnavailableException();
        return (long)await Database.ScriptEvaluateAsync(Write,
            [(RedisKey)$"session:current:{subject}", $"sessions:{subject}"], [generation, expiry, hash, subject, family, expected]) == 1;
    }

    public async Task<bool> CompareAndDeleteAsync(string subject, string generation, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        const string script = """
            local old=redis.call('GET',KEYS[1]); if not old then return 0 end
            local gen,exp,hash=string.match(old,'^([^|]+)|(%d+)|([^|]*)'); if gen~=ARGV[1] then return 0 end
            redis.call('DEL',KEYS[1],'session:refresh:'..hash); redis.call('HDEL',KEYS[2],gen)
            if tonumber(exp)>tonumber(redis.call('TIME')[1]) then redis.call('SET','revoked:'..gen,'1','EXAT',exp) end
            return 1
            """;
        return (long)await Database.ScriptEvaluateAsync(script,
            [(RedisKey)$"session:current:{subject}", $"sessions:{subject}"], [generation]) == 1;
    }
}
