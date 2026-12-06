using System.IdentityModel.Tokens.Jwt;
using Microsoft.IdentityModel.Tokens;
using UTTTGO.Api.Modules.Notifications.Application;

namespace UTTTGO.Api.Modules.Identity.Application;

public sealed class LogoutService(
    ILoginJwtGate jwtGate,
    IActiveSessionRegistry sessions,
    ISupabaseSessionRevoker supabase) : ILogoutService
{
    public async Task<LogoutResult> LogoutAsync(string token, CancellationToken cancellationToken)
    {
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

        try
        {
            var validation = await jwtGate.ValidateSessionAsync(token, subject, cancellationToken);
            if (validation == SessionValidationOutcome.Unavailable) return new(LogoutOutcome.Unavailable);
            if (validation == SessionValidationOutcome.Replaced) return new(LogoutOutcome.Replaced);
            if (validation != SessionValidationOutcome.Valid) return new(LogoutOutcome.Unauthorized);

            var ttl = DateTimeOffset.FromUnixTimeSeconds(expiration) - DateTimeOffset.UtcNow;
            if (ttl <= TimeSpan.Zero)
                return new(LogoutOutcome.Unauthorized);

            if (!await sessions.CompareAndDeleteAsync(subject, revocationId, cancellationToken))
                return new(LogoutOutcome.Replaced);
            if (!await supabase.RevokeCurrentAsync(token, cancellationToken)) return new(LogoutOutcome.Unavailable);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new(LogoutOutcome.Unavailable);
        }

        return new(LogoutOutcome.Success);
    }
}
