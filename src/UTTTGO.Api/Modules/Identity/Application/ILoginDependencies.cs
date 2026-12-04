namespace UTTTGO.Api.Modules.Identity.Application;

// An adapter must check current confirmation with Supabase Auth server, not a client claim.
public interface ISupabaseLogin
{
    Task<SupabaseLoginResult> AuthenticateAndCheckConfirmationAsync(string email, string password,
        CancellationToken cancellationToken);
}

public interface ISupabaseRefresh
{
    Task<SupabaseRefreshResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken);
}

public sealed record SupabaseLoginResult(
    bool CredentialsValid, bool EmailConfirmed, string? Subject, string? Email,
    string? AccessToken, long ExpiresIn, string? RefreshToken = null);

public sealed record SupabaseRefreshResult(bool Succeeded, bool EmailConfirmed, string? Subject,
    string? Email, string? AccessToken, long ExpiresIn, string? RefreshToken = null);

public interface ILoginProfileRepository
{
    Task<LocalLoginProfile?> FindBySubjectAsync(string subject, CancellationToken cancellationToken);
    Task<LocalLoginProfile?> ActivatePendingAsync(LocalLoginProfile profile, CancellationToken cancellationToken) =>
        Task.FromResult<LocalLoginProfile?>(null);
}

public sealed record LocalLoginProfile(string Id, string SupabaseUserId, string Email,
    string AccountStatus, IReadOnlyList<string> Roles, string? DisplayName = null,
    string? Phone = null, string? AvatarMediaAssetId = null, long Version = 0, string? SellerId = null,
    string? DeletedUserRef = null);

// A real adapter must validate JWT signature, issuer, audience, expiry and the shared Redis blacklist identifier.
public interface ILoginJwtGate
{
    Task<bool> IsValidAndNotRevokedAsync(string token, string subject, CancellationToken cancellationToken);

    async Task<SessionValidationOutcome> ValidateSessionAsync(string token, string subject,
        CancellationToken cancellationToken) =>
        await IsValidAndNotRevokedAsync(token, subject, cancellationToken)
            ? SessionValidationOutcome.Valid : SessionValidationOutcome.Invalid;
}

public enum SessionValidationOutcome { Valid, Replaced, Invalid, Unavailable }
