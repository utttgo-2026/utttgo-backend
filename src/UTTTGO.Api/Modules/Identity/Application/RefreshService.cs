using UTTTGO.Api.Modules.Identity.Contracts;

namespace UTTTGO.Api.Modules.Identity.Application;

public interface IRefreshService
{
    Task<RefreshResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken);
}

public enum RefreshOutcome { Success, Invalid, AccountSuspended, Replaced, Unavailable }
public sealed record RefreshResult(RefreshOutcome Outcome, LoginResponse? Response = null);

public sealed class RefreshService(ISupabaseRefresh supabase, ILoginProfileRepository profiles,
    IActiveSessionRegistry sessions, ILoginJwtGate jwtGate) : IRefreshService
{
    public async Task<RefreshResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        RefreshReservation? pending = null;
        try
        {
            var reservation = await sessions.ReserveAsync(
                SessionToken.HashRefreshToken(refreshToken), cancellationToken);
            if (reservation.State == RefreshSessionValidation.Replaced)
                return new(RefreshOutcome.Replaced);
            if (reservation.State != RefreshSessionValidation.Current)
                return new(RefreshOutcome.Invalid);
            pending = reservation;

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

            if (reservation.Subject != refreshed.Subject || string.IsNullOrWhiteSpace(refreshed.RefreshToken) ||
                refreshToken == refreshed.RefreshToken || !SessionToken.TryRead(refreshed.AccessToken, out var generation, out var expiresAt) ||
                !await jwtGate.IsValidAndNotRevokedAsync(refreshed.AccessToken, refreshed.Subject, cancellationToken))
                return new(RefreshOutcome.Unavailable);
            if (!await sessions.RotateAsync(reservation, generation, expiresAt, SessionToken.HashRefreshToken(refreshed.RefreshToken), cancellationToken))
                return new(RefreshOutcome.Replaced);
            pending = null;
            return new(RefreshOutcome.Success, new LoginResponse(refreshed.AccessToken, refreshed.ExpiresIn, "Bearer",
                new LoginUserResponse(profile.Id, profile.Roles.ToArray(), profile.AccountStatus), reservation.Family, refreshed.RefreshToken));
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new(RefreshOutcome.Unavailable);
        }
        finally
        {
            // A timeout may have consumed the provider credential. Never release a
            // reservation for retry. Delete only this exact reserved generation.
            if (pending is not null)
                await sessions.AbandonAsync(pending);
        }
    }
}
