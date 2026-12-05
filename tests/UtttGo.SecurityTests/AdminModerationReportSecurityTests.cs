using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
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

namespace UtttGo.SecurityTests;

public sealed class AdminModerationReportSecurityTests
{
    [Fact]
    public async Task BothAdminEndpointsRejectMissingToken()
    {
        using var factory = Factory("Admin", true);
        using var client = factory.CreateClient();
        (await client.GetAsync("/api/v1/admin/reports/weekly")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await client.PatchAsJsonAsync("/api/v1/admin/reviews/review-1/moderation",
            new { status = "HIDDEN", version = 0 })).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task NonAdminCannotModerateOrReadReport()
    {
        using var factory = Factory("Buyer", true);
        using var client = Authorized(factory);
        (await client.GetAsync("/api/v1/admin/reports/weekly")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.PatchAsJsonAsync("/api/v1/admin/reviews/review-1/moderation",
            new { status = "APPROVED", version = 0 })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task InvalidModerationStatusIsRejectedBeforeTheRepository()
    {
        var repository = new RepositoryDouble();
        using var factory = Factory("Admin", true, repository);
        using var client = Authorized(factory);
        using var response = await client.PatchAsJsonAsync("/api/v1/admin/reviews/review-1/moderation",
            new { status = "PUBLISHED", version = 0 });
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        repository.Calls.Should().Be(0);
    }

    [Fact]
    public async Task RateLimitDenialReturns429WithoutChangingReview()
    {
        var repository = new RepositoryDouble();
        using var factory = Factory("Admin", false, repository);
        using var client = Authorized(factory);
        using var response = await client.PatchAsJsonAsync("/api/v1/admin/reviews/review-1/moderation",
            new { status = "HIDDEN", version = 0 });
        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        repository.Calls.Should().Be(0);
    }

    [Fact]
    public async Task InvalidReportDependencyFailsClosed()
    {
        using var factory = Factory("Admin", true, failingReport: true);
        using var response = await Authorized(factory).GetAsync("/api/v1/admin/reports/weekly");
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    private static HttpClient Authorized(WebApplicationFactory<Program> factory)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "admin-token");
        return client;
    }

    private static WebApplicationFactory<Program> Factory(string role, bool allowed,
        RepositoryDouble? repository = null, bool failingReport = false) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ISessionService>();
            services.AddSingleton<ISessionService>(new SessionDouble(role));
            services.RemoveAll<IReviewRepository>();
            services.AddSingleton<IReviewRepository>(repository ?? new RepositoryDouble());
            services.RemoveAll<IReviewModerationAudit>();
            services.AddSingleton<IReviewModerationAudit>(new AuditDouble());
            services.RemoveAll<IAdminReviewModerationRateLimitGate>();
            services.AddSingleton<IAdminReviewModerationRateLimitGate>(new Gate(allowed));
            services.RemoveAll<IAdminWeeklyReportRateLimitGate>();
            services.AddSingleton<IAdminWeeklyReportRateLimitGate>(new Gate(allowed));
            services.RemoveAll<IWeeklyOrderMetricsReader>();
            services.AddSingleton<IWeeklyOrderMetricsReader>(new OrderMetrics(failingReport));
            services.RemoveAll<IWeeklyReviewMetricsReader>();
            services.AddSingleton<IWeeklyReviewMetricsReader>(new ReviewMetrics(failingReport));
        }));

    private sealed class SessionDouble(string role) : ISessionService
    {
        public Task<SessionResult> GetSessionAsync(string token, CancellationToken ct) => throw new NotImplementedException();
        public Task<SessionAuthorization> AuthenticateAsync(string token, CancellationToken ct) => Task.FromResult(
            new SessionAuthorization(SessionOutcome.Success,
                new LocalLoginProfile("actor-1", "subject", "actor@uttt.edu.mx", "Active", [role])));
    }

    private sealed class Gate(bool allowed) : IAdminReviewModerationRateLimitGate, IAdminWeeklyReportRateLimitGate
    {
        public Task<bool> IsAllowedAsync(string actorId, CancellationToken ct) => Task.FromResult(allowed);
    }

    private sealed class AuditDouble : IReviewModerationAudit
    {
        public Task RecordAsync(ReviewModerationAudit audit, CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class RepositoryDouble : IReviewRepository
    {
        public int Calls { get; private set; }
        public Task<ReviewRecord> CreateAsync(ReviewRecord review, CancellationToken ct) => throw new NotImplementedException();
        public Task<bool> ExistsForOrderAsync(string id, CancellationToken ct) => Task.FromResult(false);
        public Task<ReviewPage> ListForSellerAsync(string id, int page, int pageSize, CancellationToken ct) =>
            Task.FromResult(new ReviewPage([], 0));
        public Task<ReviewRatings> GetRatingsForSellerAsync(string id, CancellationToken ct) =>
            Task.FromResult(new ReviewRatings(null, 0, new Dictionary<int, long>()));
        public Task<ReviewRatings> GetRatingsForProductAsync(string id, CancellationToken ct) =>
            Task.FromResult(new ReviewRatings(null, 0, new Dictionary<int, long>()));
        public Task<ReviewModerationWriteResult> ModerateAsync(string id, long version, string status, string actorId,
            DateTime at, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(new ReviewModerationWriteResult(ReviewModerationWriteOutcome.Updated,
                new(id, 1, status, actorId, at)));
        }
    }

    private sealed class OrderMetrics(bool fail) : IWeeklyOrderMetricsReader
    {
        public Task<WeeklyOrderMetrics> GetWeeklyMetricsAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct) =>
            fail ? throw new InvalidOperationException() : Task.FromResult(new WeeklyOrderMetrics(0, 0, []));
    }

    private sealed class ReviewMetrics(bool fail) : IWeeklyReviewMetricsReader
    {
        public Task<WeeklyReviewMetrics> GetWeeklyMetricsAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct) =>
            fail ? throw new InvalidOperationException() : Task.FromResult(new WeeklyReviewMetrics(0));
    }
}
