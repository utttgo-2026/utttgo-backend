using StackExchange.Redis;
using UTTTGO.Api.Modules.Identity.Application;

namespace UTTTGO.Api.Modules.Identity.Infrastructure;

public sealed class RedisActiveSessionRegistry(IConnectionMultiplexer connection) : IActiveSessionRegistry
{
    private const string ReplaceScript = """
        local old = redis.call('GET', KEYS[1])
        if old then
          local separator = string.find(old, '|')
          if separator then
            local oldId = string.sub(old, 1, separator - 1)
            local second = string.find(old, '|', separator + 1)
            local oldExp = tonumber(string.sub(old, separator + 1, second and second - 1 or -1))
            if oldExp and oldExp > tonumber(ARGV[5]) then
              redis.call('SET', 'revoked:' .. oldId, '1', 'EXAT', oldExp)
            end
            if second then
              local oldRefreshHash = string.sub(old, second + 1)
              if oldRefreshHash ~= '' then
                redis.call('SET', 'session:refresh:' .. oldRefreshHash,
                  'replaced|' .. ARGV[4] .. '|' .. oldId, 'EXAT', oldExp)
              end
            end
          end
        end
        local refreshHash = ARGV[3]
        redis.call('SET', KEYS[1], ARGV[1] .. '|' .. ARGV[2] .. '|' .. refreshHash, 'EXAT', ARGV[2])
        redis.call('HSET', KEYS[2], ARGV[1], ARGV[2])
        if refreshHash ~= '' then redis.call('SET', 'session:refresh:' .. refreshHash,
          ARGV[4] .. '|' .. ARGV[1], 'EXAT', ARGV[2]) end
        return old
        """;

    public async Task<SessionReplacement> ReplaceAsync(string userId, string revocationId,
        long expiresAtUnix, string? refreshToken, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var refreshHash = string.IsNullOrWhiteSpace(refreshToken) ? "" : SessionToken.HashRefreshToken(refreshToken);
            var old = await connection.GetDatabase().ScriptEvaluateAsync(ReplaceScript,
                [$"session:current:{userId}", $"sessions:{userId}"],
                [revocationId, expiresAtUnix, refreshHash, userId,
                    DateTimeOffset.UtcNow.ToUnixTimeSeconds()]);
            var text = old.IsNull ? null : old.ToString();
            return new(text?.Split('|', 2)[0]);
        }
        catch (RedisException) { throw new ExternalDependencyUnavailableException(); }
    }

    public async Task<RefreshSessionValidation> ValidateRefreshTokenAsync(string refreshTokenHash,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        const string script = "local value = redis.call('GET', KEYS[1]); if not value then return 0 end; if string.sub(value, 1, 9) == 'replaced|' then return 2 end; local sep = string.find(value, '|'); local subject = string.sub(value, 1, sep - 1); local rev = string.sub(value, sep + 1); local current = redis.call('GET', 'session:current:' .. subject); if current and string.sub(current, 1, string.find(current, '|') - 1) == rev then return 1 end; return 2";
        try
        {
            var result = (long)await connection.GetDatabase().ScriptEvaluateAsync(script,
                [$"session:refresh:{refreshTokenHash}"]);
            return result switch
            {
                1 => RefreshSessionValidation.Current,
                2 => RefreshSessionValidation.Replaced,
                _ => RefreshSessionValidation.Invalid
            };
        }
        catch (RedisException) { throw new ExternalDependencyUnavailableException(); }
    }

    public async Task<bool> CompareAndDeleteAsync(string userId, string revocationId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        const string script = "local value = redis.call('GET', KEYS[1]); if value and string.sub(value, 1, string.find(value, '|') - 1) == ARGV[1] then local second = string.find(value, '|', string.find(value, '|') + 1); if second then local h = string.sub(value, second + 1); if h ~= '' then redis.call('DEL', 'session:refresh:' .. h) end end; return redis.call('DEL', KEYS[1]) else return 0 end";
        try
        {
            return (long)await connection.GetDatabase().ScriptEvaluateAsync(script,
                [$"session:current:{userId}"], [revocationId]) == 1;
        }
        catch (RedisException) { throw new ExternalDependencyUnavailableException(); }
    }
}
