using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UTTTGO.Api.Modules.Admin.Application;
using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Modules.Orders.Application;
using UTTTGO.Api.Modules.Reviews.Application;
using Xunit;

namespace UtttGo.IntegrationTests;

public sealed class AdminModerationReportEndpointTests
{
    [Fact]
    public async Task AdminCanModerateReviewWithCasAndAudit()
    {
        var reviews = new ReviewRepositoryDouble();
        var audit = new AuditDouble();
        using var factory = Factory(reviews, audit);
        using var client = AdminClient(factory);

        using var response = await client.PatchAsJsonAsync(
            "/api/v1/admin/reviews/review-1/moderation", new { status = "REJECTED", version = 0 });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("status").GetString().Should().Be("REJECTED");
        json.RootElement.GetProperty("version").GetInt64().Should().Be(1);
        json.RootElement.GetProperty("moderatedBy").GetString().Should().Be("admin-1");
        audit.Record.Should().NotBeNull();
        audit.Record!.ActorId.Should().Be("admin-1");
    }

    [Fact]
    public async Task StaleReviewVersionReturns409WithoutAudit()
    {
        var reviews = new ReviewRepositoryDouble { Version = 2 };
        var audit = new AuditDouble();
        using var factory = Factory(reviews, audit);
        using var client = AdminClient(factory);

        using var response = await client.PatchAsJsonAsync(
            "/api/v1/admin/reviews/review-1/moderation", new { status = "HIDDEN", version = 0 });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        audit.Record.Should().BeNull();
    }

    [Fact]
    public async Task WeeklyReportReturnsAggregatesWithoutPii()
    {
        using var factory = Factory(new ReviewRepositoryDouble(), new AuditDouble());
        using var client = AdminClient(factory);

        using var response = await client.GetAsync("/api/v1/admin/reports/weekly");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("ordersCount").And.Contain("revenue").And.Contain("newReviewsCount");
        body.Should().NotContain("buyerUserId").And.NotContain("email");
    }

    private static HttpClient AdminClient(WebApplicationFactory<Program> factory)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "admin-token");
        return client;
    }

    private static WebApplicationFactory<Program> Factory(ReviewRepositoryDouble reviews, AuditDouble audit) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ISessionService>();
            services.AddSingleton<ISessionService>(new SessionDouble("Admin"));
            services.RemoveAll<IReviewRepository>();
            services.AddSingleton<IReviewRepository>(reviews);
            services.RemoveAll<IReviewModerationAudit>();
            services.AddSingleton<IReviewModerationAudit>(audit);
            services.RemoveAll<IWeeklyOrderMetricsReader>();
            services.AddSingleton<IWeeklyOrderMetricsReader>(new OrderMetricsDouble());
            services.RemoveAll<IWeeklyReviewMetricsReader>();
            services.AddSingleton<IWeeklyReviewMetricsReader>(reviews);
            services.RemoveAll<IAdminReviewModerationRateLimitGate>();
            services.AddSingleton<IAdminReviewModerationRateLimitGate>(new AllowedGate());
            services.RemoveAll<IAdminWeeklyReportRateLimitGate>();
            services.AddSingleton<IAdminWeeklyReportRateLimitGate>(new AllowedGate());
        }));

    private sealed class SessionDouble(string role) : ISessionService
    {
        public Task<SessionResult> GetSessionAsync(string token, CancellationToken ct) => throw new NotImplementedException();
        public Task<SessionAuthorization> AuthenticateAsync(string token, CancellationToken ct) => Task.FromResult(
            new SessionAuthorization(SessionOutcome.Success,
                new LocalLoginProfile("admin-1", "subject", "admin@uttt.edu.mx", "Active", [role])));
    }

    private sealed class AllowedGate : IAdminReviewModerationRateLimitGate, IAdminWeeklyReportRateLimitGate
    {
        public Task<bool> IsAllowedAsync(string actorId, CancellationToken ct) => Task.FromResult(true);
    }

    private sealed class AuditDouble : IReviewModerationAudit
    {
        public ReviewModerationAudit? Record { get; private set; }
        public Task RecordAsync(ReviewModerationAudit audit, CancellationToken ct)
        {
            Record = audit;
            return Task.CompletedTask;
        }
    }

    private sealed class ReviewRepositoryDouble : IReviewRepository, IWeeklyReviewMetricsReader
    {
        public long Version { get; set; }
        public Task<ReviewRecord> CreateAsync(ReviewRecord review, CancellationToken ct) => throw new NotImplementedException();
        public Task<bool> ExistsForOrderAsync(string id, CancellationToken ct) => Task.FromResult(false);
        public Task<ReviewPage> ListForSellerAsync(string id, int page, int pageSize, CancellationToken ct) =>
            Task.FromResult(new ReviewPage([], 0));
        public Task<ReviewRatings> GetRatingsForSellerAsync(string id, CancellationToken ct) =>
            Task.FromResult(new ReviewRatings(null, 0, new Dictionary<int, long>()));
        public Task<ReviewRatings> GetRatingsForProductAsync(string id, CancellationToken ct) =>
            Task.FromResult(new ReviewRatings(null, 0, new Dictionary<int, long>()));
        public Task<ReviewModerationWriteResult> ModerateAsync(string id, long expectedVersion, string status,
            string actorId, DateTime at, CancellationToken ct)
        {
            if (expectedVersion != Version) return Task.FromResult(new ReviewModerationWriteResult(ReviewModerationWriteOutcome.Conflict));
            Version++;
            return Task.FromResult(new ReviewModerationWriteResult(ReviewModerationWriteOutcome.Updated,
                new(id, Version, status, actorId, at)));
        }
        public Task<WeeklyReviewMetrics> GetWeeklyMetricsAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct) =>
            Task.FromResult(new WeeklyReviewMetrics(2));
    }

    private sealed class OrderMetricsDouble : IWeeklyOrderMetricsReader
    {
        public Task<WeeklyOrderMetrics> GetWeeklyMetricsAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct) =>
            Task.FromResult(new WeeklyOrderMetrics(3, 120.50m, [new WeeklyOrderProduct("p1", "Tacos", 7)]));
    }
}
