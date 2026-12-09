using UTTTGO.Api.Modules.Catalog.Application;
using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Modules.Reviews.Contracts;

namespace UTTTGO.Api.Modules.Reviews.Application;

public enum ModerateReviewOutcome { Updated, Unauthorized, Forbidden, NotFound, Conflict, RateLimited, Unavailable }
public sealed record ModerateReviewResult(ModerateReviewOutcome Outcome, ReviewModerationResponse? Response = null);
public sealed record ReviewModerationAudit(string ReviewId, string ActorId, string Status,
    DateTime OccurredAtUtc, string CorrelationId);
public interface IReviewModerationAudit { Task RecordAsync(ReviewModerationAudit audit, CancellationToken cancellationToken); }
public interface IModerateReviewService
{
    Task<ModerateReviewResult> ModerateAsync(string token, string reviewId, string status, long version,
        string correlationId, CancellationToken cancellationToken);
}
public interface IAdminReviewModerationRateLimitGate
{
    Task<bool> IsAllowedAsync(string actorId, CancellationToken cancellationToken);
}
// Visibility changes move product and seller ratings. Cached product listings embed those ratings,
// so every successful change invalidates the catalog cache (best effort; entries expire in 60 s anyway).
public sealed class ModerateReviewService(ISessionService session, IReviewRepository repository,
    IReviewModerationAudit audit, IAdminReviewModerationRateLimitGate rateLimit,
    ICatalogCache? cache = null) : IModerateReviewService
{
    public async Task<ModerateReviewResult> ModerateAsync(string token, string reviewId, string status,
        long version, string correlationId, CancellationToken cancellationToken)
    {
        try
        {
            var auth = await session.AuthenticateAsync(token, cancellationToken);
            if (auth.Outcome == SessionOutcome.Unavailable) return new(ModerateReviewOutcome.Unavailable);
            if (auth.Outcome != SessionOutcome.Success || auth.Profile is null) return new(ModerateReviewOutcome.Unauthorized);
            if (!auth.Profile.Roles.Contains("Admin", StringComparer.Ordinal)) return new(ModerateReviewOutcome.Forbidden);
            if (!await rateLimit.IsAllowedAsync(auth.Profile.Id, cancellationToken)) return new(ModerateReviewOutcome.RateLimited);
            var result = await repository.ModerateAsync(reviewId, version, status, auth.Profile.Id,
                DateTime.UtcNow, cancellationToken);
            if (result.Outcome == ReviewModerationWriteOutcome.NotFound) return new(ModerateReviewOutcome.NotFound);
            if (result.Outcome == ReviewModerationWriteOutcome.Conflict) return new(ModerateReviewOutcome.Conflict);
            var review = result.Review!;
            await audit.RecordAsync(new(review.ReviewId, auth.Profile.Id, review.ModerationStatus,
                review.ModeratedAt!.Value, correlationId), cancellationToken);
            if (cache is not null) await cache.InvalidateAsync(cancellationToken);
            return new(ModerateReviewOutcome.Updated, new(review.ReviewId, review.ModerationStatus,
                review.Version, auth.Profile.Id, review.ModeratedAt.Value));
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested) { return new(ModerateReviewOutcome.Unavailable); }
    }
}
