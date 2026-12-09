using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Modules.Orders.Application;
using UTTTGO.Api.Modules.Reviews.Application;
using UTTTGO.Api.Modules.Reviews.Contracts;
using UTTTGO.Api.Shared.Moderation;
using Xunit;

namespace UtttGo.UnitTests;

public sealed class ReviewServiceTests
{
    private const string OrderId = "665f1d408b3f2a0012ab34ce";
    private const string SellerId = "665f1a108b3f2a0012ab34c1";
    private const string ProductId = "665f1c2e8b3f2a0012ab34cd";

    [Fact]
    public async Task BuyerCanReviewDeliveredOrderOnlyOnce()
    {
        var orders = new DeliveredOrderReaderDouble
        {
            Snapshot = new(OrderId, SellerFixtures.UserId, SellerId, ProductId, "Delivered",
                DateTime.UtcNow)
        };
        var reviews = new ReviewsRepositoryDouble();
        var service = CreateService(orders, reviews);

        var result = await service.CreateAsync("token", OrderId,
            new CreateReviewRequest { Rating = 5, Comment = "Excelente" }, CancellationToken.None);
        var duplicate = await service.CreateAsync("token", OrderId,
            new CreateReviewRequest { Rating = 4 }, CancellationToken.None);

        result.Outcome.Should().Be(CreateReviewOutcome.Created);
        result.Response!.SellerId.Should().Be(SellerId);
        result.Response.ProductId.Should().Be(ProductId);
        duplicate.Outcome.Should().Be(CreateReviewOutcome.AlreadyExists);
        reviews.Reviews.Should().ContainSingle();
    }

    [Fact]
    public async Task PendingOrderCannotBeReviewed()
    {
        var orders = new DeliveredOrderReaderDouble();
        var reviews = new ReviewsRepositoryDouble();
        var result = await CreateService(orders, reviews).CreateAsync("token", OrderId,
            new CreateReviewRequest { Rating = 5 }, CancellationToken.None);

        result.Outcome.Should().Be(CreateReviewOutcome.NotFound);
        reviews.Reviews.Should().BeEmpty();
    }

    [Fact]
    public async Task LegitimateNegativeCriticismIsPublished()
    {
        var reviews = new ReviewsRepositoryDouble();
        var guardrail = new GuardrailClientDouble { BlockedTerms = ["pendejo", "idiota"] };
        var result = await CreateService(DeliveredOrder(), reviews, guardrail: guardrail).CreateAsync("token",
            OrderId, new CreateReviewRequest
            {
                Rating = 2,
                Comment = "La comida llegó fría y tardó mucho. No me gustó el sabor, estaba muy salado."
            }, CancellationToken.None);

        result.Outcome.Should().Be(CreateReviewOutcome.Created);
        reviews.Reviews.Should().ContainSingle();
        guardrail.Calls.Should().NotBeEmpty();
        guardrail.Calls.Should().OnlyContain(call => call.Source == GuardrailSource.Input);
    }

    [Theory]
    [InlineData("Eres un pendejo")]
    [InlineData("Eres un p3nd3j0")]
    [InlineData("Eres un p.e.n.d.e.j.o")]
    public async Task InsultsAndSymbolEvasionsAreRejectedWithTheCommentField(string comment)
    {
        var reviews = new ReviewsRepositoryDouble();
        var guardrail = new GuardrailClientDouble { BlockedTerms = ["pendejo"] };
        var result = await CreateService(DeliveredOrder(), reviews, guardrail: guardrail).CreateAsync("token",
            OrderId, new CreateReviewRequest { Rating = 1, Comment = comment }, CancellationToken.None);

        result.Outcome.Should().Be(CreateReviewOutcome.ContentRejected);
        result.RejectedFields!.Select(field => field.Field).Should().Equal("comment");
        reviews.Reviews.Should().BeEmpty();
    }

    [Fact]
    public async Task GuardrailFailureFailsClosedAndPublishesNothing()
    {
        var reviews = new ReviewsRepositoryDouble();
        var guardrail = new GuardrailClientDouble { Unavailable = true };
        var result = await CreateService(DeliveredOrder(), reviews, guardrail: guardrail).CreateAsync("token",
            OrderId, new CreateReviewRequest { Rating = 3, Comment = "Regular" }, CancellationToken.None);

        result.Outcome.Should().Be(CreateReviewOutcome.ModerationUnavailable);
        reviews.Reviews.Should().BeEmpty();
    }

    [Fact]
    public async Task ReviewWithoutCommentSkipsTheGuardrail()
    {
        var guardrail = new GuardrailClientDouble();
        var result = await CreateService(DeliveredOrder(), new ReviewsRepositoryDouble(), guardrail: guardrail)
            .CreateAsync("token", OrderId, new CreateReviewRequest { Rating = 5 }, CancellationToken.None);

        result.Outcome.Should().Be(CreateReviewOutcome.Created);
        guardrail.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task SellerReviewsArePaginatedWithBreakdown()
    {
        var reviews = new ReviewsRepositoryDouble();
        reviews.Reviews.AddRange([
            new("r1", "o1", "b1", SellerId, ProductId, 5, "a", DateTime.UtcNow.AddMinutes(-2)),
            new("r2", "o2", "b2", SellerId, ProductId, 3, null, DateTime.UtcNow.AddMinutes(-1)),
            new("r3", "o3", "b3", "other", ProductId, 1, "no", DateTime.UtcNow)
        ]);

        var result = await new ListSellerReviewsService(new ReviewsRateLimitDouble(), reviews)
            .ListAsync(SellerId, new SellerReviewsQuery(1, 1), CancellationToken.None);

        result.Outcome.Should().Be(ListSellerReviewsOutcome.Success);
        result.Response!.TotalCount.Should().Be(2);
        result.Response.Items.Should().ContainSingle();
        result.Response.AverageRating.Should().Be(4m);
        result.Response.RatingBreakdown.One.Should().Be(0);
        result.Response.RatingBreakdown.Three.Should().Be(1);
        result.Response.RatingBreakdown.Five.Should().Be(1);
    }

    [Fact]
    public async Task HiddenAndRejectedReviewsAreExcludedFromListingsAndRatings()
    {
        var reviews = new ReviewsRepositoryDouble();
        reviews.Reviews.AddRange([
            new("r1", "o1", "b1", SellerId, ProductId, 5, "visible", DateTime.UtcNow.AddMinutes(-3)),
            new("r2", "o2", "b2", SellerId, ProductId, 1, "hidden", DateTime.UtcNow.AddMinutes(-2),
                ReviewModerationStatus.Hidden),
            new("r3", "o3", "b3", SellerId, ProductId, 1, "rejected", DateTime.UtcNow.AddMinutes(-1),
                ReviewModerationStatus.Rejected)
        ]);

        var result = await new ListSellerReviewsService(new ReviewsRateLimitDouble(), reviews)
            .ListAsync(SellerId, new SellerReviewsQuery(1, 20), CancellationToken.None);

        result.Response!.TotalCount.Should().Be(1);
        result.Response.Items.Select(item => item.ReviewId).Should().Equal("r1");
        result.Response.AverageRating.Should().Be(5m);
        result.Response.RatingBreakdown.One.Should().Be(0);
    }

    [Fact]
    public async Task SellerSeesOnlyTheReviewsOfTheSellerResolvedFromTheirSession()
    {
        var reviews = new ReviewsRepositoryDouble();
        reviews.Reviews.AddRange([
            new("r1", "o1", "b1", SellerId, ProductId, 4, "mine", DateTime.UtcNow.AddMinutes(-1)),
            new("r2", "o2", "b2", "other-seller", ProductId, 1, "theirs", DateTime.UtcNow)
        ]);
        var profile = new AuthenticatedProfileDouble
        {
            Profile = SellerFixtures.Buyer(sellerId: SellerId, withSellerRole: true)
        };

        var result = await new ListOwnSellerReviewsService(profile, new ReviewsRateLimitDouble(), reviews)
            .ListAsync("token", new SellerReviewsQuery(1, 20), CancellationToken.None);

        result.Outcome.Should().Be(ListOwnSellerReviewsOutcome.Success);
        result.Response!.Items.Select(item => item.ReviewId).Should().Equal("r1");
        result.Response.AverageRating.Should().Be(4m);
    }

    [Fact]
    public async Task BuyerWithoutSellerRoleCannotListOwnReviews()
    {
        var result = await new ListOwnSellerReviewsService(new AuthenticatedProfileDouble
        {
            Profile = SellerFixtures.Buyer()
        }, new ReviewsRateLimitDouble(), new ReviewsRepositoryDouble())
            .ListAsync("token", new SellerReviewsQuery(1, 20), CancellationToken.None);

        result.Outcome.Should().Be(ListOwnSellerReviewsOutcome.NotSeller);
    }

    private static DeliveredOrderReaderDouble DeliveredOrder() => new()
    {
        Snapshot = new(OrderId, SellerFixtures.UserId, SellerId, ProductId, "Delivered", DateTime.UtcNow)
    };

    private static CreateReviewService CreateService(DeliveredOrderReaderDouble orders,
        ReviewsRepositoryDouble reviews, AuthenticatedProfileDouble? profile = null,
        ReviewsRateLimitDouble? gate = null, GuardrailClientDouble? guardrail = null) => new(
        profile ?? new AuthenticatedProfileDouble { Profile = SellerFixtures.Buyer() },
        orders, gate ?? new ReviewsRateLimitDouble(), reviews,
        new TextModerationService(guardrail ?? new GuardrailClientDouble()),
        NullLogger<CreateReviewService>.Instance);
}
