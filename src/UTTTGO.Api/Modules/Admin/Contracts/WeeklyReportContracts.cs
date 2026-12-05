namespace UTTTGO.Api.Modules.Admin.Contracts;

public sealed record WeeklyTopProduct(string ProductId, string ProductName, long Quantity);
public sealed record WeeklyReportResponse(long OrdersCount, decimal Revenue,
    IReadOnlyList<WeeklyTopProduct> TopProducts, long NewReviewsCount,
    DateTime FromUtc, DateTime ToUtc);
