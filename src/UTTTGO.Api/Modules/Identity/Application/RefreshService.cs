using UTTTGO.Api.Modules.Identity.Contracts;

namespace UTTTGO.Api.Modules.Identity.Application;

public interface IRefreshService
{
    Task<RefreshResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken);
}

public enum RefreshOutcome { Success, Invalid, AccountSuspended, Replaced, Unavailable }
public sealed record RefreshResult(RefreshOutcome Outcome, LoginResponse? Response = null);

public sealed class RefreshService(ISupabaseRefresh supabase, ILoginProfileRepository profiles,
    IServiceProvider services) : IRefreshService
{
    public async Task<RefreshResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        try
        {
            var sessions = services.GetRequiredService<IActiveSessionRegistry>();
            var refreshState = await sessions.ValidateRefreshTokenAsync(
                SessionToken.HashRefreshToken(refreshToken), cancellationToken);
            if (refreshState == RefreshSessionValidation.Replaced)
                return new(RefreshOutcome.Replaced);
            if (refreshState == RefreshSessionValidation.Invalid)
                return new(RefreshOutcome.Invalid);

            var refreshed = await supabase.RefreshAsync(refreshToken, cancellationToken);
            if (!refreshed.Succeeded || !refreshed.EmailConfirmed || string.IsNullOrWhiteSpace(refreshed.Subject) ||
                string.IsNullOrWhiteSpace(refreshed.Email) || string.IsNullOrWhiteSpace(refreshed.AccessToken) ||
                refreshed.ExpiresIn <= 0)
                return new(RefreshOutcome.Invalid);

            var profile = await profiles.FindBySubjectAsync(refreshed.Subject, cancellationToken);
            if (profile?.AccountStatus == "Suspended") return new(RefreshOutcome.AccountSuspended);
            if (profile is null || profile.AccountStatus != "Active" ||
                profile.SupabaseUserId != refreshed.Subject ||
                !string.Equals(EmailNormalizer.Normalize(profile.Email), EmailNormalizer.Normalize(refreshed.Email), StringComparison.Ordinal) ||
                profile.Roles is null || profile.Roles.Count == 0 || profile.Roles.Any(string.IsNullOrWhiteSpace))
                return new(RefreshOutcome.Invalid);

            if (!SessionToken.TryRead(refreshed.AccessToken, out var sessionId, out var expiresAt))
                return new(RefreshOutcome.Unavailable);
            // The provider has already validated the refresh secret. Registering the new access
            // token is the atomic operation; validating it against the previous current token
            // would incorrectly classify every successful rotation as replaced.
            await sessions.ReplaceAsync(refreshed.Subject, sessionId, expiresAt,
                refreshed.RefreshToken ?? refreshToken, cancellationToken);
            return new(RefreshOutcome.Success, new LoginResponse(refreshed.AccessToken, refreshed.ExpiresIn, "Bearer",
                new LoginUserResponse(profile.Id, profile.Roles.ToArray(), profile.AccountStatus), sessionId));
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new(RefreshOutcome.Unavailable);
        }
    }
}
