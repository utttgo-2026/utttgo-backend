using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Modules.Orders.Contracts;
using UTTTGO.Api.Shared.Contracts;

namespace UTTTGO.Api.Modules.Orders.Application;

public interface IListOwnOrdersService
{
    Task<ListOwnOrdersResult> ListAsync(string token, OrderListQuery query,
        CancellationToken cancellationToken);
}

public enum ListOwnOrdersOutcome { Success, Unauthorized, RateLimited, Unavailable }

public sealed record ListOwnOrdersResult(ListOwnOrdersOutcome Outcome, BuyerOrderListResponse? Response = null);

public sealed class ListOwnOrdersService(IAuthenticatedLocalProfileReader profiles,
    IOrdersRateLimitGate rateLimit, IOrderRepository orders, IOrderReviewStatusReader reviewStatus)
    : IListOwnOrdersService
{
    public async Task<ListOwnOrdersResult> ListAsync(string token, OrderListQuery query,
        CancellationToken cancellationToken)
    {
        try
        {
            var authorization = await profiles.ReadAsync(token, cancellationToken);
            if (authorization.Outcome is AuthenticatedLocalProfileOutcome.Unauthorized
                or AuthenticatedLocalProfileOutcome.ProfileMissing)
                return new(ListOwnOrdersOutcome.Unauthorized);
            if (authorization.Outcome != AuthenticatedLocalProfileOutcome.Success
                || authorization.Profile is null)
                return new(ListOwnOrdersOutcome.Unavailable);

            var profile = authorization.Profile;
            if (!await rateLimit.IsAllowedForReadAsync(profile.Id, cancellationToken))
                return new(ListOwnOrdersOutcome.RateLimited);

            var page = await orders.ListForBuyerAsync(profile.Id, query.Status, query.Page, query.PageSize,
                cancellationToken);
            // One batch lookup for the whole page (no per-order query).
            var reviewed = page.Items.Count == 0 ? new HashSet<string>() : await reviewStatus
                .FindReviewedOrderIdsAsync(page.Items.Select(order => order.OrderId).ToList(), cancellationToken);
            var items = page.Items
                .Select(order => new BuyerOrderSummaryResponse(order.OrderId, order.ProductId, order.ProductName,
                    order.SellerId, order.BuyerUserId, order.Quantity, order.UnitPrice, order.Total,
                    order.Currency, order.Status, "buyer", order.CreatedAt, order.Notes,
                    reviewed.Contains(order.OrderId)))
                .ToList();
            return new(ListOwnOrdersOutcome.Success,
                new BuyerOrderListResponse(items, query.Page, query.PageSize, PaginationCount.FromCount(page.Total)));
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new(ListOwnOrdersOutcome.Unavailable);
        }
    }
}
