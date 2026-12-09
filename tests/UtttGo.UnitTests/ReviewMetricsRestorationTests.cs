using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using UTTTGO.Api.Modules.Catalog.Application;
using UTTTGO.Api.Modules.Catalog.Contracts;
using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Modules.Orders.Application;
using UTTTGO.Api.Modules.Reviews.Application;
using UTTTGO.Api.Modules.Reviews.Contracts;
using Xunit;

namespace UtttGo.UnitTests;

// Ratings are computed from the reviews collection on every read; only cached catalog listings can be stale.
// These tests pin both: averages follow visibility, and each visibility change invalidates the cache.
public sealed class ReviewMetricsRestorationTests
{
    private const string SellerId = "665f1a108b3f2a0012ab34c1";
    private const string ProductId = "665f1c2e8b3f2a0012ab34cd";
    private const string OrderId = "665f1d408b3f2a0012ab34ce";

    [Fact]
    public async Task HidingAndReapprovingAReviewRestoresPublicMetricsAndInvalidatesTheCache()
    {
        var reviews = new ReviewsRepositoryDouble();
        await reviews.CreateAsync(new ReviewRecord(string.Empty, "o1", "b1", SellerId, ProductId, 5, "a",
            DateTime.UtcNow.AddMinutes(-2)), CancellationToken.None);
        await reviews.CreateAsync(new ReviewRecord(string.Empty, "o2", "b2", SellerId, ProductId, 3, "b",
            DateTime.UtcNow.AddMinutes(-1)), CancellationToken.None);
        var cache = new CacheDouble();
        var moderation = new ModerateReviewService(new AdminSession(), reviews, new AuditDouble(),
            new AdminGate(), cache);
        var listing = new ListSellerReviewsService(new ReviewsRateLimitDouble(), reviews);

        var before = await listing.ListAsync(SellerId, new SellerReviewsQuery(1, 20), CancellationToken.None);
        before.Response!.AverageRating.Should().Be(4m);
        before.Response.TotalCount.Should().Be(2);

        // Hide the five-star review: averages and totals must drop to the visible review only.
        var hidden = await moderation.ModerateAsync("token", "review-1", "HIDDEN", 0, "corr", CancellationToken.None);
        hidden.Outcome.Should().Be(ModerateReviewOutcome.Updated);
        var whileHidden = await listing.ListAsync(SellerId, new SellerReviewsQuery(1, 20), CancellationToken.None);
        whileHidden.Response!.AverageRating.Should().Be(3m);
        whileHidden.Response.TotalCount.Should().Be(1);
        whileHidden.Response.RatingBreakdown.Five.Should().Be(0);

        // Re-approve with the new version: the original average must come back exactly.
        var restored = await moderation.ModerateAsync("token", "review-1", "APPROVED", 1, "corr",
            CancellationToken.None);
        restored.Outcome.Should().Be(ModerateReviewOutcome.Updated);
        var afterRestore = await listing.ListAsync(SellerId, new SellerReviewsQuery(1, 20), CancellationToken.None);
        afterRestore.Response!.AverageRating.Should().Be(4m);
        afterRestore.Response.TotalCount.Should().Be(2);
        afterRestore.Response.RatingBreakdown.Five.Should().Be(1);

        cache.Invalidations.Should().Be(2, "each successful visibility change must drop cached listings");
    }

    [Fact]
    public async Task ConflictingModerationDoesNotInvalidateTheCache()
    {
        var reviews = new ReviewsRepositoryDouble();
        await reviews.CreateAsync(new ReviewRecord(string.Empty, "o1", "b1", SellerId, ProductId, 5, null,
            DateTime.UtcNow), CancellationToken.None);
        var cache = new CacheDouble();
        var moderation = new ModerateReviewService(new AdminSession(), reviews, new AuditDouble(),
            new AdminGate(), cache);

        var result = await moderation.ModerateAsync("token", "review-1", "HIDDEN", 7, "corr", CancellationToken.None);

        result.Outcome.Should().Be(ModerateReviewOutcome.Conflict);
        cache.Invalidations.Should().Be(0);
    }

    [Fact]
    public async Task NewReviewInvalidatesCachedListingsThatEmbedRatings()
    {
        var reviews = new ReviewsRepositoryDouble();
        var cache = new CacheDouble();
        var orders = new DeliveredOrderReaderDouble
        {
            Snapshot = new(OrderId, SellerFixtures.UserId, SellerId, ProductId, "Delivered",
                DateTime.UtcNow)
        };
        var service = new CreateReviewService(new AuthenticatedProfileDouble { Profile = SellerFixtures.Buyer() },
            orders, new ReviewsRateLimitDouble(), reviews, new ApprovingTextModeration(),
            NullLogger<CreateReviewService>.Instance, cache);

        var result = await service.CreateAsync("token", OrderId,
            new CreateReviewRequest { Rating = 4 }, CancellationToken.None);

        result.Outcome.Should().Be(CreateReviewOutcome.Created);
        cache.Invalidations.Should().Be(1);
    }

    private sealed class CacheDouble : ICatalogCache
    {
        public int Invalidations { get; private set; }
        public Task InvalidateAsync(CancellationToken cancellationToken)
        {
            Invalidations++;
            return Task.CompletedTask;
        }
        public Task<ProductListResponse?> GetProductsAsync(ProductListQuery query, CancellationToken cancellationToken) =>
            Task.FromResult<ProductListResponse?>(null);
        public Task SetProductsAsync(ProductListQuery query, ProductListResponse response,
            CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<CategoryListResponse?> GetCategoriesAsync(int page, int pageSize, CancellationToken cancellationToken) =>
            Task.FromResult<CategoryListResponse?>(null);
        public Task SetCategoriesAsync(int page, int pageSize, CategoryListResponse response,
            CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class AdminSession : ISessionService
    {
        public Task<SessionResult> GetSessionAsync(string token, CancellationToken ct) => throw new NotImplementedException();
        public Task<SessionAuthorization> AuthenticateAsync(string token, CancellationToken ct) => Task.FromResult(
            new SessionAuthorization(SessionOutcome.Success,
                new LocalLoginProfile("admin-1", "sub-admin", "a@uttt.edu.mx", "Active", ["Admin"])));
    }

    private sealed class AdminGate : IAdminReviewModerationRateLimitGate
    {
        public Task<bool> IsAllowedAsync(string actorId, CancellationToken cancellationToken) => Task.FromResult(true);
    }

    private sealed class AuditDouble : IReviewModerationAudit
    {
        public Task RecordAsync(ReviewModerationAudit audit, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
