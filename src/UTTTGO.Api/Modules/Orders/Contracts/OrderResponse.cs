namespace UTTTGO.Api.Modules.Orders.Contracts;

// Public projection of an order: only the commercial data of the purchase and the
// participants. Internal identifiers of other modules are never exposed.
// HasReview is true when a review already exists for this order (any moderation status).
public sealed record OrderResponse(string OrderId, string ProductId, string ProductName, string SellerId,
    string BuyerId, int Quantity, decimal UnitPrice, decimal TotalAmount, string Currency, string PaymentMethod,
    string Status, string PickupPoint, DateTime? DeliveredAt, DateTime? CompletedAt, DateTime CreatedAt,
    DateTime UpdatedAt, long Version, string? Notes = null, bool HasReview = false);

public sealed record OrderSummaryResponse(string OrderId, string ProductId, string ProductName, string SellerId,
    string BuyerId, int Quantity, decimal UnitPrice, decimal TotalAmount, string Currency, string Status,
    string Role, DateTime CreatedAt, string? Notes = null);

// Buyer-facing list item: the seller list keeps OrderSummaryResponse unchanged.
public sealed record BuyerOrderSummaryResponse(string OrderId, string ProductId, string ProductName,
    string SellerId, string BuyerId, int Quantity, decimal UnitPrice, decimal TotalAmount, string Currency,
    string Status, string Role, DateTime CreatedAt, string? Notes, bool HasReview);

public sealed record OrderListResponse(IReadOnlyList<OrderSummaryResponse> Items, int Page, int PageSize,
    int TotalCount);

public sealed record BuyerOrderListResponse(IReadOnlyList<BuyerOrderSummaryResponse> Items, int Page,
    int PageSize, int TotalCount);
