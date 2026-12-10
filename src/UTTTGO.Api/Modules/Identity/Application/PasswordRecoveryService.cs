namespace UTTTGO.Api.Modules.Identity.Application;

public interface IPasswordRecoveryService
{
    Task<PasswordRecoveryRequestOutcome> RequestAsync(string email, CancellationToken cancellationToken);
    Task<PasswordResetOutcome> ResetAsync(string accessToken, string newPassword, CancellationToken cancellationToken);
}

public enum PasswordRecoveryRequestOutcome { Accepted, RateLimited, Unavailable }

public enum PasswordResetOutcome { Updated, InvalidToken, WeakPassword, Rejected, RateLimited, Unavailable }

public enum SupabasePasswordUpdateResult { Updated, InvalidToken, WeakPassword, Rejected }

public interface IPasswordRecoveryRateLimitGate
{
    // email == null: partition by client IP only (reset). Otherwise IP and normalized email.
    Task<bool> IsAllowedAsync(string? email, CancellationToken cancellationToken);
}

// Adapter over Supabase Auth recovery endpoints. Throws ExternalDependencyUnavailableException on 5xx or transport faults.
public interface ISupabasePasswordRecovery
{
    Task RequestRecoveryAsync(string email, CancellationToken cancellationToken);
    Task<SupabasePasswordUpdateResult> UpdatePasswordAsync(string accessToken, string newPassword,
        CancellationToken cancellationToken);
}

public sealed class PasswordRecoveryService(
    IPasswordRecoveryRateLimitGate rateLimit,
    ISupabasePasswordRecovery supabase,
    ISupabaseSessionRevoker sessions) : IPasswordRecoveryService
{
    public async Task<PasswordRecoveryRequestOutcome> RequestAsync(string email, CancellationToken cancellationToken)
    {
        try
        {
            email = EmailNormalizer.Normalize(email);
            if (!await rateLimit.IsAllowedAsync(email, cancellationToken))
                return PasswordRecoveryRequestOutcome.RateLimited;

            // Supabase decides internally whether the address exists; this method never branches on that answer,
            // so the caller cannot tell registered from unregistered addresses.
            await supabase.RequestRecoveryAsync(email, cancellationToken);
            return PasswordRecoveryRequestOutcome.Accepted;
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return PasswordRecoveryRequestOutcome.Unavailable;
        }
    }

    public async Task<PasswordResetOutcome> ResetAsync(string accessToken, string newPassword,
        CancellationToken cancellationToken)
    {
        try
        {
            if (!await rateLimit.IsAllowedAsync(null, cancellationToken))
                return PasswordResetOutcome.RateLimited;

            var result = await supabase.UpdatePasswordAsync(accessToken, newPassword, cancellationToken);
            if (result != SupabasePasswordUpdateResult.Updated)
                return result switch
                {
                    SupabasePasswordUpdateResult.InvalidToken => PasswordResetOutcome.InvalidToken,
                    SupabasePasswordUpdateResult.WeakPassword => PasswordResetOutcome.WeakPassword,
                    _ => PasswordResetOutcome.Rejected
                };

            // Best effort: Supabase global sign-out ends the sessions that refresh from this account.
            // Failures are logged by the adapter and do not undo the password change.
            await sessions.RevokeGloballyAsync(accessToken, cancellationToken);
            return PasswordResetOutcome.Updated;
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return PasswordResetOutcome.Unavailable;
        }
    }
}
