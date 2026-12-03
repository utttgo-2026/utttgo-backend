using UTTTGO.Api.Modules.Admin.Contracts;
using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Modules.Orders.Application;
using UTTTGO.Api.Modules.Reviews.Application;

namespace UTTTGO.Api.Modules.Admin.Application;

public enum WeeklyReportOutcome { Success, Unauthorized, Forbidden, RateLimited, Unavailable }
public sealed record WeeklyReportResult(WeeklyReportOutcome Outcome, WeeklyReportResponse? Response = null);
public interface IWeeklyReportService { Task<WeeklyReportResult> GetAsync(string token, CancellationToken cancellationToken); }
public interface IAdminWeeklyReportRateLimitGate
{
    Task<bool> IsAllowedAsync(string actorId, CancellationToken cancellationToken);
}
public sealed class WeeklyReportService(ISessionService session, IWeeklyOrderMetricsReader orders,
    IWeeklyReviewMetricsReader reviews, IAdminWeeklyReportRateLimitGate rateLimit) : IWeeklyReportService
{
    public async Task<WeeklyReportResult> GetAsync(string token, CancellationToken cancellationToken)
    {
        try
        {
            var auth = await session.AuthenticateAsync(token, cancellationToken);
            if (auth.Outcome == SessionOutcome.Unavailable) return new(WeeklyReportOutcome.Unavailable);
            if (auth.Outcome != SessionOutcome.Success || auth.Profile is null) return new(WeeklyReportOutcome.Unauthorized);
            if (!auth.Profile.Roles.Contains("Admin", StringComparer.Ordinal)) return new(WeeklyReportOutcome.Forbidden);
            if (!await rateLimit.IsAllowedAsync(auth.Profile.Id, cancellationToken)) return new(WeeklyReportOutcome.RateLimited);
            var to = DateTime.UtcNow;
            var from = to.AddDays(-7);
            var orderTask = orders.GetWeeklyMetricsAsync(from, to, cancellationToken);
            var reviewTask = reviews.GetWeeklyMetricsAsync(from, to, cancellationToken);
            await Task.WhenAll(orderTask, reviewTask);
            var order = await orderTask;
            var review = await reviewTask;
            return new(WeeklyReportOutcome.Success, new(order.OrdersCount, order.Revenue,
                order.TopProducts.Select(item => new WeeklyTopProduct(item.ProductId, item.ProductName, item.Quantity)).ToArray(),
                review.NewReviewsCount, from, to));
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested) { return new(WeeklyReportOutcome.Unavailable); }
    }
}
