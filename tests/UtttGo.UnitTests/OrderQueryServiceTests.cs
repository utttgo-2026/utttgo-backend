using FluentAssertions;
using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Modules.Orders.Application;
using UTTTGO.Api.Modules.Orders.Contracts;
using Xunit;

namespace UtttGo.UnitTests;

public sealed class OrderQueryServiceTests
{
    private static LocalLoginProfile SellerProfile() =>
        SellerFixtures.Buyer(withSellerRole: true, sellerId: OrderFixtures.SellerId);

    [Fact]
    public async Task BuyerSeesOnlyItsOwnOrders()
    {
        var orders = new OrdersRepository();
        orders.Orders[OrderFixtures.OrderId] = OrderFixtures.Order();
        orders.Orders["665f1d408b3f2a0012ab34cf"] = OrderFixtures.Order(buyerUserId: "other-buyer");
        var service = new ListOwnOrdersService(
            new AuthenticatedProfileDouble { Profile = SellerFixtures.Buyer() },
            new OrdersRateLimitGate(), orders, new ReviewStatusDouble());

        var result = await service.ListAsync("token", new OrderListQuery(1, 20, null), CancellationToken.None);

        result.Outcome.Should().Be(ListOwnOrdersOutcome.Success);
        result.Response!.TotalCount.Should().Be(1);
        result.Response.Items.Should().HaveCount(1);
        result.Response.Items[0].OrderId.Should().Be(OrderFixtures.OrderId);
        result.Response.Items[0].Role.Should().Be("buyer");
        result.Response.Items[0].TotalAmount.Should().Be(171.00m);
        result.Response.Items[0].Currency.Should().Be("MXN");
        result.Response.Items[0].SellerId.Should().Be(OrderFixtures.SellerId);
        result.Response.Items[0].BuyerId.Should().Be(OrderFixtures.BuyerUserId);
        result.Response.Items[0].UnitPrice.Should().Be(85.50m);
    }

    [Fact]
    public async Task ListingCanBeFilteredByStatus()
    {
        var orders = new OrdersRepository();
        orders.Orders[OrderFixtures.OrderId] = OrderFixtures.Order();
        orders.Orders["665f1d408b3f2a0012ab34cf"] = OrderFixtures.Order() with { Status = "Accepted" };
        var service = new ListOwnOrdersService(
            new AuthenticatedProfileDouble { Profile = SellerFixtures.Buyer() },
            new OrdersRateLimitGate(), orders, new ReviewStatusDouble());

        var result = await service.ListAsync("token", new OrderListQuery(1, 20, "Accepted"),
            CancellationToken.None);

        result.Response!.Items.Should().HaveCount(1);
        result.Response.Items[0].Status.Should().Be("Accepted");
    }

    [Fact]
    public async Task ListingWithoutSessionIsUnauthorized()
    {
        var service = new ListOwnOrdersService(
            new AuthenticatedProfileDouble { Outcome = AuthenticatedLocalProfileOutcome.Unauthorized },
            new OrdersRateLimitGate(), new OrdersRepository(), new ReviewStatusDouble());

        var result = await service.ListAsync("token", new OrderListQuery(1, 20, null), CancellationToken.None);

        result.Outcome.Should().Be(ListOwnOrdersOutcome.Unauthorized);
    }

    [Fact]
    public async Task RateLimitedListingDoesNotReadTheOrders()
    {
        var orders = new OrdersRepository();
        var service = new ListOwnOrdersService(
            new AuthenticatedProfileDouble { Profile = SellerFixtures.Buyer() },
            new OrdersRateLimitGate { Allowed = false }, orders, new ReviewStatusDouble());

        var result = await service.ListAsync("token", new OrderListQuery(1, 20, null), CancellationToken.None);

        result.Outcome.Should().Be(ListOwnOrdersOutcome.RateLimited);
        orders.ListCalls.Should().Be(0);
    }

    [Fact]
    public async Task BuyerReadsItsOwnOrder()
    {
        var orders = new OrdersRepository();
        orders.Orders[OrderFixtures.OrderId] = OrderFixtures.Order();
        var service = new GetOrderService(new AuthenticatedProfileDouble { Profile = SellerFixtures.Buyer() },
            new OrdersRateLimitGate(), orders, new ReviewStatusDouble());

        var result = await service.GetAsync("token", OrderFixtures.OrderId, CancellationToken.None);

        result.Outcome.Should().Be(GetOrderOutcome.Found);
        result.Response!.OrderId.Should().Be(OrderFixtures.OrderId);
        result.Response.BuyerId.Should().Be(OrderFixtures.BuyerUserId);
        result.Response.UnitPrice.Should().Be(85.50m);
        result.Response.TotalAmount.Should().Be(171.00m);
        result.Response.Status.Should().Be("Pending");
        result.Response.SellerId.Should().Be(OrderFixtures.SellerId);
        result.Response.ProductName.Should().Be(OrderFixtures.Order().ProductName);
    }

    [Fact]
    public async Task SellerOfTheOrderReadsIt()
    {
        var orders = new OrdersRepository();
        orders.Orders[OrderFixtures.OrderId] = OrderFixtures.Order();
        var service = new GetOrderService(
            new AuthenticatedProfileDouble { Profile = SellerProfile() }, new OrdersRateLimitGate(), orders, new ReviewStatusDouble());

        var result = await service.GetAsync("token", OrderFixtures.OrderId, CancellationToken.None);

        result.Outcome.Should().Be(GetOrderOutcome.Found);
    }

    [Fact]
    public async Task ThirdPartyDoesNotSeeTheOrder()
    {
        var orders = new OrdersRepository();
        orders.Orders[OrderFixtures.OrderId] = OrderFixtures.Order();
        var stranger = new LocalLoginProfile("other-user-id", "sub-2", "otro@uttt.edu.mx", "Active", ["Buyer"]);
        var service = new GetOrderService(
            new AuthenticatedProfileDouble { Profile = stranger }, new OrdersRateLimitGate(), orders, new ReviewStatusDouble());

        var result = await service.GetAsync("token", OrderFixtures.OrderId, CancellationToken.None);

        result.Outcome.Should().Be(GetOrderOutcome.NotFound);
        result.Response.Should().BeNull();
    }

    [Fact]
    public async Task UnknownOrderIsNotFound()
    {
        var service = new GetOrderService(
            new AuthenticatedProfileDouble { Profile = SellerFixtures.Buyer() },
            new OrdersRateLimitGate(), new OrdersRepository(), new ReviewStatusDouble());

        var result = await service.GetAsync("token", OrderFixtures.UnknownOrderId, CancellationToken.None);

        result.Outcome.Should().Be(GetOrderOutcome.NotFound);
    }

    [Fact]
    public async Task BuyerListFlagsOnlyTheOrdersThatHaveAReview()
    {
        var orders = new OrdersRepository();
        orders.Orders[OrderFixtures.OrderId] = OrderFixtures.Order();
        orders.Orders["665f1d408b3f2a0012ab34cf"] = OrderFixtures.Order() with { OrderId = "665f1d408b3f2a0012ab34cf" };
        var reviewStatus = new ReviewStatusDouble { Reviewed = { OrderFixtures.OrderId } };
        var service = new ListOwnOrdersService(new AuthenticatedProfileDouble { Profile = SellerFixtures.Buyer() },
            new OrdersRateLimitGate(), orders, reviewStatus);

        var result = await service.ListAsync("token", new OrderListQuery(1, 20, null), CancellationToken.None);

        result.Response!.Items.Single(item => item.OrderId == OrderFixtures.OrderId).HasReview.Should().BeTrue();
        result.Response.Items.Single(item => item.OrderId == "665f1d408b3f2a0012ab34cf").HasReview.Should().BeFalse();
    }

    [Fact]
    public async Task BuyerListResolvesReviewsWithOneBatchLookup()
    {
        var orders = new OrdersRepository();
        orders.Orders[OrderFixtures.OrderId] = OrderFixtures.Order();
        orders.Orders["665f1d408b3f2a0012ab34cf"] = OrderFixtures.Order() with { OrderId = "665f1d408b3f2a0012ab34cf" };
        var reviewStatus = new ReviewStatusDouble();
        var service = new ListOwnOrdersService(new AuthenticatedProfileDouble { Profile = SellerFixtures.Buyer() },
            new OrdersRateLimitGate(), orders, reviewStatus);

        await service.ListAsync("token", new OrderListQuery(1, 20, null), CancellationToken.None);

        reviewStatus.Calls.Should().HaveCount(1);
        reviewStatus.Calls[0].Should().BeEquivalentTo(new[] { OrderFixtures.OrderId, "665f1d408b3f2a0012ab34cf" });
    }

    [Fact]
    public async Task OrderDetailFlagsAnOrderWithAReview()
    {
        var orders = new OrdersRepository();
        orders.Orders[OrderFixtures.OrderId] = OrderFixtures.Order();
        var service = new GetOrderService(new AuthenticatedProfileDouble { Profile = SellerFixtures.Buyer() },
            new OrdersRateLimitGate(), orders, new ReviewStatusDouble { Reviewed = { OrderFixtures.OrderId } });

        var result = await service.GetAsync("token", OrderFixtures.OrderId, CancellationToken.None);

        result.Response!.HasReview.Should().BeTrue();
    }
}

internal sealed class ReviewStatusDouble : IOrderReviewStatusReader
{
    public HashSet<string> Reviewed { get; } = [];
    public List<IReadOnlyCollection<string>> Calls { get; } = [];

    public Task<IReadOnlySet<string>> FindReviewedOrderIdsAsync(IReadOnlyCollection<string> orderIds,
        CancellationToken cancellationToken)
    {
        Calls.Add(orderIds.ToList());
        return Task.FromResult<IReadOnlySet<string>>(Reviewed.Where(orderIds.Contains).ToHashSet());
    }
}
