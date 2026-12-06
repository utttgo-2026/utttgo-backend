namespace UTTTGO.Api.Modules.Identity.Application;

public interface ILogoutService
{
    Task<LogoutResult> LogoutAsync(string token, CancellationToken cancellationToken);
}

public enum LogoutOutcome
{
    Success,
    Replaced,
    Unauthorized,
    Unavailable
}

public sealed record LogoutResult(LogoutOutcome Outcome);

public interface IJwtRevocationStore
{
    Task<bool> TryRevokeAsync(string jti, TimeSpan ttl, CancellationToken cancellationToken);
}

public interface ISupabaseSessionRevoker
{
    Task<bool> RevokeCurrentAsync(string accessToken, CancellationToken cancellationToken) => Task.FromResult(false);
    Task RevokeGloballyAsync(string accessToken, CancellationToken cancellationToken);
}
