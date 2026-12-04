using System.IdentityModel.Tokens.Jwt;
using Microsoft.IdentityModel.Tokens;
using UTTTGO.Api.Modules.Notifications.Application;

namespace UTTTGO.Api.Modules.Identity.Application;

public sealed class LogoutService(
    ILoginJwtGate jwtGate,
    IJwtRevocationStore revocations,
    ISupabaseSessionRevoker supabase, IDeviceTokenStore? deviceTokens = null,
    IAuthenticatedLocalProfileReader? profiles = null, IServiceProvider? services = null) : ILogoutService
{
    public async Task<LogoutResult> LogoutAsync(string token, CancellationToken cancellationToken)
    {
        _ = supabase;
        _ = deviceTokens;
        _ = profiles;
        JwtSecurityToken parsed;
        try
        {
            parsed = new JwtSecurityTokenHandler().ReadJwtToken(token);
        }
        catch (Exception exception) when (exception is ArgumentException or SecurityTokenException)
        {
            return new(LogoutOutcome.Unauthorized);
        }

        var subject = parsed.Payload.Sub;
        if (string.IsNullOrWhiteSpace(subject) || parsed.Payload.Expiration is not { } expiration)
            return new(LogoutOutcome.Unauthorized);

        var revocationId = JwtRevocationIdentifier.For(parsed, token);

        var validation = await jwtGate.ValidateSessionAsync(token, subject, cancellationToken);
        if (validation == SessionValidationOutcome.Replaced) return new(LogoutOutcome.Replaced);
        if (validation != SessionValidationOutcome.Valid) return new(LogoutOutcome.Unauthorized);

        var ttl = DateTimeOffset.FromUnixTimeSeconds(expiration) - DateTimeOffset.UtcNow;
        if (ttl <= TimeSpan.Zero)
            return new(LogoutOutcome.Unauthorized);

        try
        {
            if (!await revocations.TryRevokeAsync(revocationId, ttl, cancellationToken))
                return new(LogoutOutcome.Unauthorized);
            var sessions = services?.GetService<IActiveSessionRegistry>();
            if (sessions is not null && !await sessions.CompareAndDeleteAsync(subject, revocationId, cancellationToken))
                return new(LogoutOutcome.Replaced);
        }
        catch (ExternalDependencyUnavailableException)
        {
            return new(LogoutOutcome.Unavailable);
        }

        return new(LogoutOutcome.Success);
    }
}
