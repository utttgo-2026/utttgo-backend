namespace UTTTGO.Api.Modules.Identity.Application;

public interface IAdminUserStatusWriter
{
    Task<AdminUserStatusTarget?> FindAsync(string userId, CancellationToken cancellationToken);
    Task<AdminUserStatusWriteResult> SetStatusAsync(string userId, string expectedStatus,
        string newStatus, CancellationToken cancellationToken);
}

public sealed record AdminUserStatusTarget(string Id, string SupabaseUserId, string AccountStatus,
    string? SellerId);

public enum AdminUserStatusWriteOutcome { Updated, Unchanged, Missing, Conflict }

public sealed record AdminUserStatusWriteResult(AdminUserStatusWriteOutcome Outcome,
    AdminUserStatusTarget? Target = null, string? PreviousStatus = null);

// This is deliberately narrower than the session implementation: Admin never owns session data.
public interface IAccountSessionRevoker
{
    Task RevokeAllAsync(string supabaseUserId, CancellationToken cancellationToken);
}

public interface IActiveSessionRegistry
{
    Task<SessionReplacement> ReplaceAsync(string supabaseUserId, string revocationId, long expiresAtUnix,
        string refreshToken, CancellationToken cancellationToken, string? family = null);
    Task<RefreshReservation> ReserveAsync(string hash, CancellationToken ct);
    Task AbandonAsync(RefreshReservation reservation);
    Task<bool> RotateAsync(RefreshReservation reservation, string generation, long accessExpiry, string newHash, CancellationToken ct);
    Task<bool> CompareAndDeleteAsync(string supabaseUserId, string revocationId,
        CancellationToken cancellationToken);
}

public sealed record SessionReplacement(string? ReplacedRevocationId);
public enum RefreshSessionValidation { Current, Replaced, Invalid }
public sealed record RefreshReservation(RefreshSessionValidation State, string Subject = "", string Expected = "", string Family = "");
