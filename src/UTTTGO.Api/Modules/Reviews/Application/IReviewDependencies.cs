using UTTTGO.Api.Modules.Reviews.Contracts;

namespace UTTTGO.Api.Modules.Reviews.Application;

public interface IReviewRepository
{
    Task<ReviewRecord> CreateAsync(ReviewRecord review, CancellationToken cancellationToken);
    Task<bool> ExistsForOrderAsync(string orderId, CancellationToken cancellationToken);
    Task<ReviewPage> ListForSellerAsync(string sellerId, int page, int pageSize,
        CancellationToken cancellationToken);
    Task<ReviewRatings> GetRatingsForSellerAsync(string sellerId, CancellationToken cancellationToken);
    Task<ReviewRatings> GetRatingsForProductAsync(string productId, CancellationToken cancellationToken);
    Task<ReviewModerationWriteResult> ModerateAsync(string reviewId, long expectedVersion,
        string status, string actorId, DateTime moderatedAt, CancellationToken cancellationToken);
}

public interface IReviewsRateLimitGate
{
    Task<bool> IsAllowedForCreateAsync(string userId, CancellationToken cancellationToken);
    Task<bool> IsAllowedForReadAsync(CancellationToken cancellationToken);
}

public static class ReviewModerationStatus
{
    // Only APPROVED reviews are public: listings, averages and breakdowns exclude every other status.
    public const string Approved = "APPROVED";
    public const string Rejected = "REJECTED";
    public const string Hidden = "HIDDEN";
}

public sealed record ReviewRecord(string ReviewId, string OrderId, string BuyerUserId, string SellerId,
    string ProductId, int Rating, string? Comment, DateTime CreatedAt,
    string ModerationStatus = ReviewModerationStatus.Approved);

public sealed record ReviewPage(IReadOnlyList<ReviewRecord> Items, long Total);

public sealed record ReviewRatings(decimal? Average, long Count, IReadOnlyDictionary<int, long> Breakdown);
public sealed record ReviewModerationTarget(string ReviewId, long Version, string ModerationStatus,
    string ModeratedBy, DateTime? ModeratedAt);
public enum ReviewModerationWriteOutcome { Updated, NotFound, Conflict }
public sealed record ReviewModerationWriteResult(ReviewModerationWriteOutcome Outcome,
    ReviewModerationTarget? Review = null);
public sealed record WeeklyReviewMetrics(long NewReviewsCount);
// Published aggregate-only read contract. Consumers never receive review documents.
public interface IWeeklyReviewMetricsReader
{
    Task<WeeklyReviewMetrics> GetWeeklyMetricsAsync(DateTime fromUtc, DateTime toUtc,
        CancellationToken cancellationToken);
}
