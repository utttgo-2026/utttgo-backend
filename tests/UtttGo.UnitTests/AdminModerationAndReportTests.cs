using FluentAssertions;
using UTTTGO.Api.Modules.Admin.Application;
using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Modules.Orders.Application;
using UTTTGO.Api.Modules.Reviews.Application;
using Xunit;

namespace UtttGo.UnitTests;

public sealed class AdminModerationAndReportTests
{
    [Fact]
    public async Task NonAdminCannotModerateReview()
    {
        var repository = new ModerationRepository();
        var result = await new ModerateReviewService(new Session("Buyer"), repository, new Audit(), new Gate())
            .ModerateAsync("token", "review-1", "HIDDEN", 0, "corr", CancellationToken.None);
        result.Outcome.Should().Be(ModerateReviewOutcome.Forbidden);
        repository.Calls.Should().Be(0);
    }

    [Fact]
    public async Task ModerationUsesCasAndAuditsUtcActor()
    {
        var repository = new ModerationRepository();
        var audit = new Audit();
        var result = await new ModerateReviewService(new Session("Admin"), repository, audit, new Gate())
            .ModerateAsync("token", "review-1", "REJECTED", 0, "corr", CancellationToken.None);
        result.Outcome.Should().Be(ModerateReviewOutcome.Updated);
        result.Response!.Version.Should().Be(1);
        audit.Record!.ActorId.Should().Be("admin");
        audit.Record.OccurredAtUtc.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public async Task WeeklyReportReturnsOnlyOwnerAggregates()
    {
        var result = await new WeeklyReportService(new Session("Admin"),
            new Orders(), new Reviews(), new Gate()).GetAsync("token", CancellationToken.None);
        result.Outcome.Should().Be(WeeklyReportOutcome.Success);
        result.Response!.OrdersCount.Should().Be(3);
        result.Response.Revenue.Should().Be(120.50m);
        result.Response.TopProducts.Should().ContainSingle(item => item.ProductId == "p1" && item.Quantity == 7);
        result.Response.NewReviewsCount.Should().Be(2);
    }

    private sealed class Session(string role) : ISessionService
    {
        public Task<SessionResult> GetSessionAsync(string token, CancellationToken ct) => throw new NotImplementedException();
        public Task<SessionAuthorization> AuthenticateAsync(string token, CancellationToken ct) => Task.FromResult(
            new SessionAuthorization(SessionOutcome.Success, new LocalLoginProfile("admin", "sub", "a@utt.edu.mx", "Active", [role])));
    }
    private sealed class ModerationRepository : IReviewRepository
    {
        public int Calls { get; private set; }
        public Task<ReviewRecord> CreateAsync(ReviewRecord r, CancellationToken ct) => throw new NotImplementedException();
        public Task<bool> ExistsForOrderAsync(string id, CancellationToken ct) => throw new NotImplementedException();
        public Task<ReviewPage> ListForSellerAsync(string id, int p, int s, CancellationToken ct) => throw new NotImplementedException();
        public Task<ReviewRatings> GetRatingsForSellerAsync(string id, CancellationToken ct) => throw new NotImplementedException();
        public Task<ReviewRatings> GetRatingsForProductAsync(string id, CancellationToken ct) => throw new NotImplementedException();
        public Task<ReviewModerationWriteResult> ModerateAsync(string id, long version, string status, string actorId, DateTime at, CancellationToken ct)
        {
            Calls++; return Task.FromResult(new ReviewModerationWriteResult(ReviewModerationWriteOutcome.Updated,
            new(id, 1, status, actorId, at)));
        }
    }
    private sealed class Audit : IReviewModerationAudit
    { public ReviewModerationAudit? Record; public Task RecordAsync(ReviewModerationAudit a, CancellationToken ct) { Record = a; return Task.CompletedTask; } }
    private sealed class Gate : IAdminReviewModerationRateLimitGate, IAdminWeeklyReportRateLimitGate
    { public Task<bool> IsAllowedAsync(string actorId, CancellationToken ct) => Task.FromResult(true); }
    private sealed class Orders : IWeeklyOrderMetricsReader
    { public Task<WeeklyOrderMetrics> GetWeeklyMetricsAsync(DateTime f, DateTime t, CancellationToken ct) => Task.FromResult(new WeeklyOrderMetrics(3, 120.50m, [new("p1", "Tacos", 7)])); }
    private sealed class Reviews : IWeeklyReviewMetricsReader
    { public Task<WeeklyReviewMetrics> GetWeeklyMetricsAsync(DateTime f, DateTime t, CancellationToken ct) => Task.FromResult(new WeeklyReviewMetrics(2)); }
}
