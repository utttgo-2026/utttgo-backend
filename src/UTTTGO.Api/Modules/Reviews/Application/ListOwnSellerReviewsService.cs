using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Modules.Reviews.Contracts;

namespace UTTTGO.Api.Modules.Reviews.Application;

public interface IListOwnSellerReviewsService
{
    Task<ListOwnSellerReviewsResult> ListAsync(string token, SellerReviewsQuery query,
        CancellationToken cancellationToken);
}

public enum ListOwnSellerReviewsOutcome
{
    Success, Unauthorized, AccountNotActive, NotSeller, RateLimited, Unavailable
}

public sealed record ListOwnSellerReviewsResult(ListOwnSellerReviewsOutcome Outcome,
    SellerReviewsResponse? Response = null);

// "Mis reseñas": the seller is resolved from the authenticated local profile, never from a client-sent id.
public sealed class ListOwnSellerReviewsService(IAuthenticatedLocalProfileReader profiles,
    IReviewsRateLimitGate rateLimit, IReviewRepository reviews) : IListOwnSellerReviewsService
{
    public async Task<ListOwnSellerReviewsResult> ListAsync(string token, SellerReviewsQuery query,
        CancellationToken cancellationToken)
    {
        try
        {
            var authorization = await profiles.ReadAsync(token, cancellationToken);
            if (authorization.Outcome is AuthenticatedLocalProfileOutcome.Unauthorized
                or AuthenticatedLocalProfileOutcome.ProfileMissing)
                return new(ListOwnSellerReviewsOutcome.Unauthorized);
            if (authorization.Outcome != AuthenticatedLocalProfileOutcome.Success || authorization.Profile is null)
                return new(ListOwnSellerReviewsOutcome.Unavailable);

            var profile = authorization.Profile;
            if (!string.Equals(profile.AccountStatus, "Active", StringComparison.Ordinal))
                return new(ListOwnSellerReviewsOutcome.AccountNotActive);
            if (!profile.Roles.Contains("Seller", StringComparer.Ordinal) ||
                string.IsNullOrWhiteSpace(profile.SellerId))
                return new(ListOwnSellerReviewsOutcome.NotSeller);
            if (!await rateLimit.IsAllowedForReadAsync(cancellationToken))
                return new(ListOwnSellerReviewsOutcome.RateLimited);

            var response = await ListSellerReviewsService.BuildAsync(reviews, profile.SellerId!, query,
                cancellationToken);
            return new(ListOwnSellerReviewsOutcome.Success, response);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new(ListOwnSellerReviewsOutcome.Unavailable);
        }
    }
}
