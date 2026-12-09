using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Modules.Orders.Application;
using Xunit;

namespace UtttGo.SecurityTests;

public sealed class SellerOrdersSecurityTests
{
    private const string Path = "/api/v1/sellers/me/orders";

    [Fact]
    public async Task ReadingSellerOrdersWithoutSessionIsUnauthorizedAndQueriesNothing()
    {
        var orders = new OrdersRepositoryDouble();
        using var factory = Factory(orders);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(Path);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync()).Should().Contain("UNAUTHORIZED").And.Contain("correlationId");
        orders.ListForSellerCalls.Should().Be(0);
    }

    [Theory]
    [InlineData(AuthenticatedLocalProfileOutcome.Unauthorized)]
    [InlineData(AuthenticatedLocalProfileOutcome.ProfileMissing)]
    public async Task InvalidSessionIsRejectedAndQueriesNothing(AuthenticatedLocalProfileOutcome outcome)
    {
        var orders = new OrdersRepositoryDouble();
        using var factory = Factory(orders, profile: new AuthenticatedProfileDouble { Outcome = outcome });
        using var client = Authorized(factory);

        using var response = await client.GetAsync(Path);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync()).Should().Contain("UNAUTHORIZED");
        orders.ListForSellerCalls.Should().Be(0);
    }

    [Fact]
    public async Task InactiveSellerAccountIsForbidden()
    {
        var orders = new OrdersRepositoryDouble();
        using var factory = Factory(orders, profile: Profile(
            SellerFixtures.Profile("Pending", true, OrderFixtures.SellerId)));
        using var client = Authorized(factory);

        using var response = await client.GetAsync(Path);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync()).Should().Contain("SELLER_ACCOUNT_NOT_ACTIVE");
        orders.ListForSellerCalls.Should().Be(0);
    }

    [Fact]
    public async Task BuyerWithoutSellerRoleIsForbidden()
    {
        var orders = new OrdersRepositoryDouble();
        using var factory = Factory(orders, profile: Profile(SellerFixtures.Profile("Active")));
        using var client = Authorized(factory);

        using var response = await client.GetAsync(Path);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync()).Should().Contain("SELLER_ROLE_REQUIRED");
        orders.ListForSellerCalls.Should().Be(0);
    }

    [Fact]
    public async Task RateLimitDenialReturnsTooManyRequestsWithoutQueryingOrders()
    {
        var orders = new OrdersRepositoryDouble();
        using var factory = Factory(orders, gate: new OrdersRateLimitDouble { Allowed = false });
        using var client = Authorized(factory);

        using var response = await client.GetAsync(Path);

        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        (await response.Content.ReadAsStringAsync()).Should().Contain("RATE_LIMITED");
        orders.ListForSellerCalls.Should().Be(0);
    }

    [Fact]
    public async Task RateLimitStoreFailureFailsClosedWithoutLeakingDetails()
    {
        var orders = new OrdersRepositoryDouble();
        using var factory = Factory(orders, gate: new OrdersRateLimitDouble { Fail = true });
        using var client = Authorized(factory);

        using var response = await client.GetAsync(Path);

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadAsStringAsync()).Should().Contain("ORDER_UNAVAILABLE")
            .And.NotContain("internal-secret");
        orders.ListForSellerCalls.Should().Be(0);
    }

    [Fact]
    public async Task RepositoryFailureFailsClosedWithoutLeakingDetails()
    {
        var orders = new OrdersRepositoryDouble { Fail = true };
        using var factory = Factory(orders);
        using var client = Authorized(factory);

        using var response = await client.GetAsync(Path);

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadAsStringAsync()).Should().Contain("ORDER_UNAVAILABLE")
            .And.NotContain("internal-secret");
    }

    [Fact]
    public async Task OnlyOwnOrdersAreReturnedAndTheClientCannotChooseTheSeller()
    {
        var orders = new OrdersRepositoryDouble();
        orders.Orders[OrderFixtures.OrderId] = OrderFixtures.Order();
        orders.Orders["665f1d408b3f2a0012ab34cf"] = OrderFixtures.Order(sellerId: "665f1a108b3f2a0012ab34c2") with
        {
            OrderId = "665f1d408b3f2a0012ab34cf"
        };
        using var factory = Factory(orders);
        using var client = Authorized(factory);

        using var response = await client.GetAsync($"{Path}?sellerId=665f1a108b3f2a0012ab34c2");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        orders.LastSellerId.Should().Be(OrderFixtures.SellerId);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("totalCount").GetInt32().Should().Be(1);
        body.RootElement.GetProperty("items")[0].GetProperty("sellerId").GetString()
            .Should().Be(OrderFixtures.SellerId);
    }

    [Fact]
    public async Task TokenIsNeverEchoedInTheSellerInbox()
    {
        var orders = new OrdersRepositoryDouble();
        orders.Orders[OrderFixtures.OrderId] = OrderFixtures.Order();
        using var factory = Factory(orders);
        using var client = Authorized(factory, "seller-secret-marker");

        using var response = await client.GetAsync(Path);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().NotContain("seller-secret-marker");
    }

    private static AuthenticatedProfileDouble Profile(LocalLoginProfile profile) =>
        new() { Profile = profile };

    private static HttpClient Authorized(WebApplicationFactory<Program> factory, string token = "seller-token")
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static WebApplicationFactory<Program> Factory(
        OrdersRepositoryDouble? orders = null,
        OrdersRateLimitDouble? gate = null,
        AuthenticatedProfileDouble? profile = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IAuthenticatedLocalProfileReader>();
            services.RemoveAll<IOrdersRateLimitGate>();
            services.RemoveAll<IOrderRepository>();
            services.AddSingleton<IAuthenticatedLocalProfileReader>(profile ?? Profile(OrderFixtures.SellerActor()));
            services.AddSingleton<IOrdersRateLimitGate>(gate ?? new OrdersRateLimitDouble());
            services.AddSingleton<IOrderRepository>(orders ?? new OrdersRepositoryDouble());
            services.RemoveAll<IOrderReviewStatusReader>();
            services.AddSingleton<IOrderReviewStatusReader>(new ReviewedOrdersDouble());
        }));
}
