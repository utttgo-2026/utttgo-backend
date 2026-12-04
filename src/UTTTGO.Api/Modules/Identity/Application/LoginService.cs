using UTTTGO.Api.Modules.Identity.Contracts;
using UTTTGO.Api.Modules.Identity.Validators;

namespace UTTTGO.Api.Modules.Identity.Application;

public interface ILoginService
{
    Task<LoginResult> LoginAsync(string email, string password, CancellationToken cancellationToken);
}

public enum LoginOutcome { Success, InvalidCredentials, AccountSuspended, RateLimited, Unavailable }

public sealed record LoginResult(LoginOutcome Outcome, LoginResponse? Response = null);

public sealed class LoginService(
    IAuthRateLimitGate rateLimit,
    ISupabaseLogin supabase,
    ILoginProfileRepository profiles,
    ILoginJwtGate jwtGate,
    IExplicitReauthenticationStore? reauthentication = null,
    IServiceProvider? services = null) : ILoginService
{
    public async Task<LoginResult> LoginAsync(string email, string password, CancellationToken cancellationToken)
    {
        try
        {
            email = EmailNormalizer.Normalize(email);
            if (!await rateLimit.IsAllowedAsync(cancellationToken))
                return new LoginResult(LoginOutcome.RateLimited);

            if (!RegisterRequestValidator.HasInstitutionalDomain(email))
                return new LoginResult(LoginOutcome.InvalidCredentials);

            var identity = await supabase.AuthenticateAndCheckConfirmationAsync(email, password, cancellationToken);
            if (!identity.CredentialsValid || !identity.EmailConfirmed)
                return new LoginResult(LoginOutcome.InvalidCredentials);

            if (string.IsNullOrWhiteSpace(identity.Subject) ||
                !string.Equals(EmailNormalizer.Normalize(identity.Email ?? string.Empty), email, StringComparison.Ordinal))
                return new LoginResult(LoginOutcome.InvalidCredentials);

            // Never create a missing profile or trust identity/roles from the token.
            var profile = await profiles.FindBySubjectAsync(identity.Subject, cancellationToken);
            if (profile?.AccountStatus == "Suspended") return new LoginResult(LoginOutcome.AccountSuspended);
            if (profile is null || profile.AccountStatus is not ("Active" or "PendingEmailVerification") ||
                string.IsNullOrWhiteSpace(profile.Id) ||
                !string.Equals(profile.SupabaseUserId, identity.Subject, StringComparison.Ordinal) ||
                !string.Equals(EmailNormalizer.Normalize(profile.Email), EmailNormalizer.Normalize(identity.Email ?? string.Empty), StringComparison.Ordinal) ||
                profile.Roles is null || profile.Roles.Count == 0 ||
                profile.Roles.Any(string.IsNullOrWhiteSpace))
                return new LoginResult(LoginOutcome.InvalidCredentials);

            if (string.IsNullOrWhiteSpace(identity.AccessToken) || identity.ExpiresIn <= 0)
                return new LoginResult(LoginOutcome.Unavailable);

            if (!await jwtGate.IsValidAndNotRevokedAsync(identity.AccessToken, identity.Subject,
                    cancellationToken))
                return new LoginResult(LoginOutcome.InvalidCredentials);

            if (profile.AccountStatus == "PendingEmailVerification")
            {
                profile = await profiles.ActivatePendingAsync(profile, cancellationToken);
                if (profile is null || profile.AccountStatus != "Active" ||
                    !string.Equals(profile.SupabaseUserId, identity.Subject, StringComparison.Ordinal) ||
                    !string.Equals(EmailNormalizer.Normalize(profile.Email), EmailNormalizer.Normalize(identity.Email ?? string.Empty), StringComparison.Ordinal))
                    return new LoginResult(LoginOutcome.InvalidCredentials);
            }

            if (reauthentication is not null)
                await reauthentication.MarkAsync(identity.AccessToken, identity.ExpiresIn, cancellationToken);

            string? sessionId = null;
            if (services is not null && SessionToken.TryRead(identity.AccessToken, out var revocationId, out var expiresAt))
            {
                var sessions = services.GetService<IActiveSessionRegistry>();
                if (sessions is null) return new LoginResult(LoginOutcome.Unavailable);
                await sessions.ReplaceAsync(identity.Subject, revocationId, expiresAt, identity.RefreshToken,
                    cancellationToken);
                sessionId = revocationId;
            }

            return new LoginResult(LoginOutcome.Success,
                new LoginResponse(identity.AccessToken, identity.ExpiresIn, "Bearer",
                    new LoginUserResponse(profile.Id, profile.Roles.ToArray(), profile.AccountStatus), sessionId));
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Never expose credentials, provider details or partially issued sessions.
            return new LoginResult(LoginOutcome.Unavailable);
        }
    }
}
